using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Common.Domain.Entities;
using Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext;

namespace Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;

// Request-scoped. Profile contents stay within both ownership filters except for an explicit copy
// or routing an authenticated Google notification. Cross-workspace conflicts use indexed keys.
internal sealed class IntegrationVault(
    IntegrationsDbContext db, TenantDbContext tenants, IDataProtectionProvider protection)
{
    private Dictionary<string, IntegrationProfile>? profiles;
    private PlanRegistration? registration;
    private Guid userId;
    private Guid tenantId;
    private Dictionary<string, IntegrationProfile> Profiles => profiles ??
        throw new InvalidOperationException("The integration scope was not initialized.");

    public async Task Open(CancellationToken ct)
    {
        if (profiles != null)
        {
            if (userId != db.UserId || tenantId != db.TenantId)
                throw new ApiErrorException("integration_access_denied", 403);
            return;
        }

        userId = db.UserId;
        tenantId = db.TenantId;
        await VerifyMember(tenantId, ct);
        profiles = await db.Profiles.AsNoTracking().ToDictionaryAsync(p => p.Kind, ct);
        if (profiles.Values.SingleOrDefault(p => p.RegistrationId != null)?.RegistrationId is { } id)
            registration = await db.Registrations.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    private async Task VerifyMember(Guid tenant, CancellationToken ct)
    {
        if (tenant == Guid.Empty || userId == Guid.Empty ||
            !await tenants.ActiveMemberships.AnyAsync(
                row => row.TenantId == tenant && row.UserId == userId, ct))
            throw new ApiErrorException("integration_access_denied", 403);
    }

    public Guid? Id(string kind) => Profiles.GetValueOrDefault(kind)?.Id;

    // Save the encrypted settings and the routing keys together. Concurrent assignments of
    // the same mailbox must agree on its topic even when the subscriptions are different.
    public async Task SavePushRoute<T>(string kind, T settings, string? mailbox, string? topic,
        string? subscription, CancellationToken ct) where T : class
    {
        if (subscription == null)
        {
            Write(kind, settings);
            var cleared = Profiles[kind];
            cleared.PushSubscriptionKey = cleared.PushMailboxKey = cleared.PushTopicKey = null;
            return;
        }

        ArgumentNullException.ThrowIfNull(mailbox);
        ArgumentNullException.ThrowIfNull(topic);
        var row = Profiles[kind];
        var mailboxKey = RouteKey(mailbox.ToLowerInvariant());
        var topicKey = RouteKey(topic);
        var subscriptionKey = RouteKey(subscription);
        if (row.PushSubscriptionKey == subscriptionKey && row.PushMailboxKey == mailboxKey &&
            row.PushTopicKey == topicKey)
        {
            Write(kind, settings);
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        // Only query for conflicts. Never load other owners' profiles or credentials.
        var others = db.Profiles.IgnoreQueryFilters().Where(p => p.Id != row.Id);
        if (await others.AnyAsync(p => p.PushSubscriptionKey == subscriptionKey, ct))
            throw new ApiErrorException("mail_subscription_in_use", 409);
        if (await others.AnyAsync(p => p.PushMailboxKey == mailboxKey && p.PushTopicKey != topicKey, ct))
            throw new ApiErrorException("mail_topic_conflict", 409);

        Write(kind, settings);
        row.PushSubscriptionKey = subscriptionKey;
        row.PushMailboxKey = mailboxKey;
        row.PushTopicKey = topicKey;
        try
        {
            await Commit(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception ex) when (ex.GetBaseException() is Npgsql.PostgresException
            { SqlState: Npgsql.PostgresErrorCodes.SerializationFailure })
        {
            throw new ApiErrorException("integration_changed", 409);
        }
    }

    public Task<bool> SharesMailbox(string kind, CancellationToken ct)
    {
        var row = Profiles[kind];
        return row.PushMailboxKey == null ? Task.FromResult(false) :
            db.Profiles.IgnoreQueryFilters().AnyAsync(p => p.Id != row.Id && p.PushMailboxKey == row.PushMailboxKey, ct);
    }

    private static string RouteKey(string value) =>
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));

    public T? Read<T>(string kind) where T : class =>
        Profiles.TryGetValue(kind, out var row) ? Read<T>(row) : null;

    public async Task<T?> ReadSource<T>(Guid source, string kind, CancellationToken ct) where T : class
    {
        if (source == tenantId)
            throw new ApiErrorException("integration_source_invalid", 422);
        await VerifyMember(source, ct);
        var row = await db.Profiles.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(p => p.TenantId == source && p.UserId == userId && p.Kind == kind, ct);
        return row == null ? null : Read<T>(row);
    }

    public async Task<(Guid User, T Settings)> Subscription<T>(Guid tenant, Guid id, string kind, CancellationToken ct)
        where T : class
    {
        var row = await db.Profiles.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id && p.TenantId == tenant && p.Kind == kind && p.PushSubscriptionKey != null, ct);
        if (row == null) throw new ApiErrorException("invalid_origin", 403);
        return (row.UserId, Read<T>(row));
    }

    public void Write<T>(string kind, T value, Guid? registrationId = null) where T : class
    {
        if (!Profiles.TryGetValue(kind, out var row))
        {
            row = new IntegrationProfile
            {
                Id = Guid.NewGuid(), TenantId = tenantId, UserId = userId, Kind = kind, ProtectedValue = ""
            };
            Profiles.Add(kind, row);
            db.Profiles.Add(row);
        }
        else if (db.Entry(row).State == EntityState.Detached)
        {
            db.Profiles.Attach(row);
        }
        row.RegistrationId = registrationId;
        row.ProtectedValue = Protector(row).Protect(JsonSerializer.Serialize(value));
    }

    public void Remove(string kind)
    {
        if (Profiles.Remove(kind, out var row)) db.Profiles.Remove(row);
    }

    private IDataProtector Protector(IntegrationProfile row) => protection.CreateProtector(
        "Querify.Integrations.v1", row.TenantId.ToString(), row.UserId.ToString(), row.Id.ToString(), row.Kind);

    private T Read<T>(IntegrationProfile row) where T : class =>
        Unprotect<T>(Protector(row), row.ProtectedValue);

    private static T Unprotect<T>(IDataProtector protector, string value) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(protector.Unprotect(value)) ?? throw new JsonException();
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            throw new ApiErrorException("integration_storage_unavailable", 503);
        }
    }

    // The rotating token is encrypted separately. Tenant links and model choices remain independent.
    private IDataProtector GrantProtector(Guid id) =>
        protection.CreateProtector("Querify.Integrations.Plan.v1", userId.ToString(), id.ToString());

    public T? Grant<T>(Guid id) where T : class => registration?.Id == id
        ? Unprotect<T>(GrantProtector(id), registration.ProtectedValue)
        : null;

    public void SaveGrant<T>(Guid id, T value)
    {
        if (registration?.Id != id)
        {
            registration = new PlanRegistration { Id = id, UserId = userId, ProtectedValue = "" };
            db.Registrations.Add(registration);
        }
        else if (db.Entry(registration).State == EntityState.Detached)
        {
            db.Registrations.Attach(registration);
        }
        registration.ProtectedValue = GrantProtector(id).Protect(JsonSerializer.Serialize(value));
    }

    public async Task LinkGrant(Guid id, CancellationToken ct)
    {
        registration = await db.Registrations.AsNoTracking().FirstOrDefaultAsync(row => row.Id == id, ct)
            ?? throw new ApiErrorException("chatgpt_disconnected", 422);
    }

    public async Task<bool> UnlinkGrant(Guid id, CancellationToken ct)
    {
        if (registration?.Id != id ||
            await db.Profiles.IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(p => p.UserId == userId && p.TenantId != tenantId && p.RegistrationId == id, ct))
            return false;

        db.Registrations.Remove(registration);
        registration = null;
        return true;
    }

    public async Task Commit(CancellationToken ct)
    {
        if (!db.ChangeTracker.HasChanges()) return;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ApiErrorException("integration_changed", 409);
        }
        catch (DbUpdateException error) when (error.InnerException is Npgsql.PostgresException
                   { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation or Npgsql.PostgresErrorCodes.ForeignKeyViolation })
        {
            throw new ApiErrorException("integration_changed", 409);
        }
    }
}
