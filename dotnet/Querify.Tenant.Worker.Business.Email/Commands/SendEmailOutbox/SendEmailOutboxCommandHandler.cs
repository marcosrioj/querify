using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Enums;
using Querify.Tenant.Worker.Business.Email.Abstractions;
using Querify.Tenant.Worker.Business.Email.Options;

namespace Querify.Tenant.Worker.Business.Email.Commands.SendEmailOutbox;

public sealed class SendEmailOutboxCommandHandler(
    TenantDbContext db,
    IOptionsMonitor<EmailProcessingOptions> settings,
    ISystemEmailTransport transport) : IRequestHandler<SendEmailOutboxCommand>
{
    public async Task Handle(SendEmailOutboxCommand command, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        if (!settings.CurrentValue.PlanningRemindersEnabled || command.ProcessingToken == Guid.Empty)
            throw new ReminderUnavailableException();

        // Re-read both the lease and the recipient. Never forward old mail to a replacement address.
        var message = await (
            from mail in db.EmailOutboxes.AsNoTracking()
            join member in db.ActiveMemberships on mail.TenantUserId equals member.Id
            where mail.Id == command.Id && mail.ProcessingToken == command.ProcessingToken &&
                  mail.Status == ControlPlaneMessageStatus.Processing && mail.LockedUntilDateUtc > now &&
                  mail.TenantUserId == command.TenantUserId && mail.ExpiresDateUtc > now &&
                  !string.IsNullOrWhiteSpace(member.User.ExternalId) && member.User.Email == mail.RecipientEmail
            select mail).SingleOrDefaultAsync(cancellationToken);
        if (message == null) throw new ReminderUnavailableException();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var lease = message.LockedUntilDateUtc!.Value;
        var remaining = (lease < message.ExpiresDateUtc ? lease : message.ExpiresDateUtc) - DateTime.UtcNow;
        if (remaining <= TimeSpan.Zero) throw new ReminderUnavailableException();
        timeout.CancelAfter(remaining);
        await transport.SendAsync(message, timeout.Token);
    }
}

internal sealed class ReminderUnavailableException : Exception;
