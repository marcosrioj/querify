using Querify.Integrations.Portal.Business.Mail.Commands.DisconnectGmail;
using Querify.Integrations.Portal.Business.Mail.Commands.CopyGmail;
using Querify.Integrations.Portal.Business.Mail.Commands.CompleteGmail;
using Querify.Integrations.Portal.Business.Mail.Commands.ConnectGmail;
using Querify.Models.Integrations.Dtos.Connection;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Telemetry;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.Commands.ConfigureMail;
using Querify.Integrations.Portal.Business.Mail.Commands.ConfigureGoogle;
using Querify.Integrations.Portal.Business.Mail.Commands.CreateMailDraft;
using Querify.Integrations.Portal.Business.Mail.Commands.CreateMailLabel;
using Querify.Integrations.Portal.Business.Mail.Commands.DeleteMailDraft;
using Querify.Integrations.Portal.Business.Mail.Commands.DeleteMailLabel;
using Querify.Integrations.Portal.Business.Mail.Commands.ForwardMail;
using Querify.Integrations.Portal.Business.Mail.Commands.ModifyMail;
using Querify.Integrations.Portal.Business.Mail.Commands.ReceiveMail;
using Querify.Integrations.Portal.Business.Mail.Commands.ReplyMail;
using Querify.Integrations.Portal.Business.Mail.Commands.SendMail;
using Querify.Integrations.Portal.Business.Mail.Commands.SendMailDraft;
using Querify.Integrations.Portal.Business.Mail.Commands.StartMailWatch;
using Querify.Integrations.Portal.Business.Mail.Commands.StopMailWatch;
using Querify.Integrations.Portal.Business.Mail.Commands.TrashMail;
using Querify.Integrations.Portal.Business.Mail.Commands.UpdateMailDraft;
using Querify.Integrations.Portal.Business.Mail.Commands.UpdateMailLabel;
using Querify.Integrations.Portal.Business.Mail.Queries.GetMailAttachment;
using Querify.Integrations.Portal.Business.Mail.Queries.GetMailDraft;
using Querify.Integrations.Portal.Business.Mail.Queries.GetMailMessage;
using Querify.Integrations.Portal.Business.Mail.Queries.GetMailStatus;
using Querify.Integrations.Portal.Business.Mail.Queries.GetMailThread;
using Querify.Integrations.Portal.Business.Mail.Queries.ListMailDrafts;
using Querify.Integrations.Portal.Business.Mail.Queries.ListMailLabels;
using Querify.Integrations.Portal.Business.Mail.Queries.SearchMail;
using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Service;

public sealed class MailService(ISender sender) : IMailService
{
    public async Task<MailStatusDto> Status(CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.Status");
        return await sender.Send(new GetMailStatusQuery(), ct);
    }

    public async Task<bool> ConfigureGoogle(GoogleSettingsRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.ConfigureGoogle");
        return await sender.Send(new ConfigureGoogleCommand(request), ct);
    }

    public async Task<bool> RemoveGoogle(CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.RemoveGoogle");
        return await sender.Send(new DisconnectGmailCommand(RemoveGoogle: true), ct);
    }

    public async Task<string> SendMessage(MailSendRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.Send");
        return await sender.Send(new SendMailCommand(request), ct);
    }

    public async Task<bool> Configure(MailSettingsRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.Configure");
        return await sender.Send(new ConfigureMailCommand(request), ct);
    }

    public async Task<bool> Watch(CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.Watch");
        return await sender.Send(new StartMailWatchCommand(), ct);
    }

    public async Task<bool> StopWatch(CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.StopWatch");
        return await sender.Send(new StopMailWatchCommand(), ct);
    }

    public async Task<bool> Receive(Guid tenantId, Guid id, MailPushRequestDto request, string? authorization, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.Receive");
        return await sender.Send(new ReceiveMailCommand(tenantId, id, request, authorization), ct);
    }

    public async Task<MailSearchPageDto> Search(MailSearchRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.Search");
        return await sender.Send(new SearchMailQuery(request), ct);
    }

    public async Task<MailMessageDto> GetMessage(string id, CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.GetMessage");
        return await sender.Send(new GetMailMessageQuery(id), ct);
    }

    public async Task<MailThreadDto> GetThread(string id, CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.GetThread");
        return await sender.Send(new GetMailThreadQuery(id), ct);
    }

    public async Task<MailAttachmentContentDto> GetAttachment(
        string messageId,
        string partId,
        CancellationToken ct
    )
    {
        using var activity = FeatureTelemetry.Start("Mail.GetAttachment");
        return await sender.Send(new GetMailAttachmentQuery(messageId, partId), ct);
    }

    public async Task<MailLabelDto[]> Labels(CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.Labels");
        return await sender.Send(new ListMailLabelsQuery(), ct);
    }

    public async Task<MailDraftPageDto> Drafts(MailDraftSearchRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.Drafts");
        return await sender.Send(new ListMailDraftsQuery(request), ct);
    }

    public async Task<MailDraftDto> GetDraft(string id, CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.GetDraft");
        return await sender.Send(new GetMailDraftQuery(id), ct);
    }

    public async Task<string> Reply(MailReplyRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.Reply");
        return await sender.Send(new ReplyMailCommand(request), ct);
    }

    public async Task<string> Forward(MailForwardRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.Forward");
        return await sender.Send(new ForwardMailCommand(request), ct);
    }

    public async Task<string> SendDraft(MailDraftActionRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.SendDraft");
        return await sender.Send(new SendMailDraftCommand(request), ct);
    }

    public async Task<string> CreateDraft(MailDraftCreateRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.CreateDraft");
        return await sender.Send(new CreateMailDraftCommand(request), ct);
    }

    public async Task<bool> UpdateDraft(string id, MailDraftUpdateRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.UpdateDraft");
        return await sender.Send(new UpdateMailDraftCommand(id, request), ct);
    }

    public async Task<bool> DeleteDraft(MailDraftActionRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.DeleteDraft");
        return await sender.Send(new DeleteMailDraftCommand(request), ct);
    }

    public async Task<string> CreateLabel(MailLabelCreateRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.CreateLabel");
        return await sender.Send(new CreateMailLabelCommand(request), ct);
    }

    public async Task<bool> UpdateLabel(string id, MailLabelUpdateRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.UpdateLabel");
        return await sender.Send(new UpdateMailLabelCommand(id, request), ct);
    }

    public async Task<bool> DeleteLabel(string id, CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.DeleteLabel");
        return await sender.Send(new DeleteMailLabelCommand(id), ct);
    }

    public async Task<bool> Modify(MailModifyRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.Modify");
        return await sender.Send(new ModifyMailCommand(request), ct);
    }

    public async Task<bool> Trash(MailTrashRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("Mail.Trash");
        return await sender.Send(new TrashMailCommand(request), ct);
    }

    public async Task<string> ConnectGmail(CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.ConnectGmail");
        return await sender.Send(new ConnectGmailCommand(), ct);
    }

    public async Task<bool> CompleteGmail(AuthorizationRequestDto request, CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.CompleteGmail");
        return await sender.Send(new CompleteGmailCommand(request), ct);
    }

    public async Task<bool> CopyGmail(CopyRequestDto request, CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.CopyGmail");
        return await sender.Send(new CopyGmailCommand(request), ct);
    }

    public async Task<bool> DisconnectGmail(CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("Mail.DisconnectGmail");
        return await sender.Send(new DisconnectGmailCommand(), ct);
    }
}
