using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.BusinessRules;
using Querify.Integrations.Portal.Business.Mail.Compose;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Recording;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.UpdateMailDraft;

// Replace a draft's recipients, text and files. Its conversation, reply headers and, unless replaced,
// subject stay. The log compares the draft before and after the change.
internal sealed class UpdateMailDraftCommandHandler(
    GoogleMail gmail,
    IGoogleMailCredentials credentials,
    MailHistory history
) : IRequestHandler<UpdateMailDraftCommand, bool>
{
    public async Task<bool> Handle(UpdateMailDraftCommand command, CancellationToken ct)
    {
        var id = MailboxRules.DraftId(command.Id);
        var request = command.Request;
        var (draft, subject) = MailboxRules.Validate(request);
        var access = await credentials.RequireModify(ct);
        var link = await history.Open(
            request.ListId,
            request.TaskId,
            request.EventId,
            $"gmail draft={id}",
            ct
        );
        var current = (await gmail.GetDraft(access.Token, id, full: true, ct)).Message!;
        var before = MailHistory.Snapshot(current);
        subject ??= before["Subject"] ?? "";

        ct.ThrowIfCancellationRequested();
        var raw = MailMime.Build(
            access.Email,
            draft.To,
            draft.Cc,
            draft.Bcc,
            subject,
            draft.Body,
            draft.Attachments,
            MailCompose.KeepThreading(current.Payload)
        );
        await gmail.UpdateDraft(access.Token, id, raw, current.ThreadId, ct);
        var after = new Dictionary<string, string?>
        {
            ["To"] = MailHistory.Recipients(draft.To),
            ["Cc"] = MailHistory.Recipients(draft.Cc),
            ["Bcc"] = MailHistory.Recipients(draft.Bcc),
            ["Subject"] = subject.Length == 0 ? null : subject,
            // The caller may have echoed a reply read from Gmail, including its quoted text.
            ["Body"] = before["Body"] == null ? null : MailHistory.DraftBody(draft.Body),
            ["Attachments"] = MailHistory.Files(draft.Attachments),
        };
        var fields = new List<FieldChange> { new("Gmail draft", null, id) };
        fields.AddRange(before.Select(pair => new FieldChange(pair.Key, pair.Value, after[pair.Key])));
        if (link.Linked != null)
        {
            fields.Add(link.Linked);
        }
        await history.Record("mail_draft_update", link, fields);
        return true;
    }
}
