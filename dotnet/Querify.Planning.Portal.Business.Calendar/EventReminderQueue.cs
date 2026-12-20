using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Common.EntityFramework.Tenant.Enums;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Planning.Common.Domain.BusinessRules.Schedule;
using Querify.Planning.Common.Domain.Entities;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Common.Persistence.PlanningDb.Projections;

namespace Querify.Planning.Portal.Business.Calendar;

internal sealed class EventReminderQueue(IServiceProvider provider) : IEventReminderQueue
{
    private const string Cancelled = "Reminder cancelled.";
    private sealed record Slot(Guid Id, string Title, string LocalStart, DateTime Due, DateTime Expiry);

    public async Task Save(PlanningDbContext db, Func<Task> save, CancellationToken token)
    {
        var changes = db.ChangeTracker.Entries<PlanningRecord>()
            .Where(e => e.Entity.Kind == "event" && e.State is EntityState.Modified or EntityState.Added)
            .ToArray();
        var before = changes.Where(e => e.State == EntityState.Modified)
            .SelectMany(e => Slots((PlanningRecord)e.OriginalValues.ToObject())).Select(s => s.Id).ToArray();
        var after = changes.SelectMany(e => Slots(e.Entity)).ToDictionary(s => s.Id);
        var ids = before.Union(after.Keys).ToArray();
        if (ids.Length == 0)
        {
            await save();
            return;
        }

        // Hold the occurrence lock across the outbox update. An obsolete etag cannot cancel newer mail.
        // Use a separate control-plane context to avoid committing unrelated changes from the request.
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await save();
        await using var tenant = ActivatorUtilities.CreateInstance<TenantDbContext>(provider);
        var owner = await tenant.ActiveMemberships
            .Where(m => m.TenantId == db.TenantId && m.UserId == db.UserId)
            .Select(m => new { m.Id, m.User.Email, m.User.Language, m.Tenant.Name })
            .SingleOrDefaultAsync(token) ?? throw new ApiErrorException("Workspace membership required.", 403);

        var queued = await tenant.EmailOutboxes.Where(m => ids.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, token);
        foreach (var mail in queued.Values.Where(m => !after.ContainsKey(m.Id) &&
                     m.Status is ControlPlaneMessageStatus.Pending or ControlPlaneMessageStatus.Processing))
        {
            mail.Status = ControlPlaneMessageStatus.Failed;
            mail.LastError = Cancelled;
            mail.NextAttemptDateUtc = null;
            mail.ProcessingToken = null;
            mail.LockedUntilDateUtc = null;
        }

        var now = DateTime.UtcNow;
        var portuguese = owner.Language?.StartsWith("pt", StringComparison.OrdinalIgnoreCase) == true;
        var subject = portuguese ? "Querify · Lembrete de evento" : "Querify · Event reminder";
        foreach (var slot in after.Values.Where(s => s.Due >= now))
        {
            if (!MailAddress.TryCreate(owner.Email, out var address) || address.Address != owner.Email)
                throw new ApiErrorException("Check the event owner's email.", 422);
            if (!queued.TryGetValue(slot.Id, out var mail))
            {
                mail = new EmailOutbox
                {
                    Id = slot.Id, TenantUserId = owner.Id, RecipientEmail = owner.Email,
                    Subject = subject, HtmlBody = "", NextAttemptDateUtc = slot.Due
                };
                tenant.EmailOutboxes.Add(mail);
            }
            else if (mail.Status == ControlPlaneMessageStatus.Failed && mail.LastError == Cancelled)
            {
                mail.Status = ControlPlaneMessageStatus.Pending;
                mail.AttemptCount = 0;
                mail.LastError = null;
                mail.NextAttemptDateUtc = slot.Due;
            }
            else if (mail.Status != ControlPlaneMessageStatus.Pending) continue;

            mail.TenantUserId = owner.Id;
            mail.RecipientEmail = owner.Email;
            mail.ExpiresDateUtc = slot.Expiry;
            mail.Subject = subject;
            mail.TextBody = $"{owner.Name}\n{slot.Title}\n{slot.LocalStart}";
            mail.HtmlBody = $"<p>{WebUtility.HtmlEncode(owner.Name)}</p><p><strong>{WebUtility.HtmlEncode(slot.Title)}</strong>" +
                            $"<br>{WebUtility.HtmlEncode(slot.LocalStart)}</p>";
        }

        if (tenant.ChangeTracker.HasChanges()) await tenant.SaveChangesAsync(token);
        await tx.CommitAsync(token);
    }

    private static IEnumerable<Slot> Slots(PlanningRecord record)
    {
        if (record.IsDeleted || record.CompletedUtc != null || record.ReminderMode != "custom") yield break;
        var reminders = JsonSerializer.Deserialize<CalendarReminderDto[]>(record.RemindersJson) ?? [];
        foreach (var minutes in reminders.Where(r => r.Method == "email").Select(r => r.Minutes).Distinct())
        {
            var zone = ScheduleRules.Zone(record.Zone);
            var start = record.StartUtc ?? EventView.StartOfDay(record.DueDate!.Value, zone);
            var expiry = minutes > 0 ? start : record.EndUtc ?? EventView.StartOfDay(record.EndDate!.Value, zone);
            if (start.Ticks < TimeSpan.FromMinutes(minutes).Ticks) continue;
            var local = TimeZoneInfo.ConvertTimeFromUtc(start, zone);
            // PostgreSQL round-trips timestamps at microsecond precision.
            var key = FormattableString.Invariant(
                $"planning/email/{record.TenantId:N}/{record.UserId:N}/{record.Id:N}/{start.Ticks / 10}/{minutes}");
            var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 16));
            yield return new Slot(id, record.Title, $"{local:yyyy-MM-dd HH:mm} ({zone.Id})", start.AddMinutes(-minutes), expiry);
        }
    }
}
