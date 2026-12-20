using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.BusinessRules;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Recording;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.CreateMailLabel;

internal sealed class CreateMailLabelCommandHandler(
    GoogleMail gmail,
    IGoogleMailCredentials credentials,
    MailHistory history
) : IRequestHandler<CreateMailLabelCommand, string>
{
    public async Task<string> Handle(CreateMailLabelCommand command, CancellationToken ct)
    {
        var request = command.Request;
        MailboxRules.Validate(request);
        var access = await credentials.RequireModify(ct);
        var created = await gmail.CreateLabel(
            access.Token,
            MailLabels.Body(
                request.Name,
                request.LabelListVisibility,
                request.MessageListVisibility,
                request.BackgroundColor,
                request.TextColor
            ),
            ct
        );
        var fields = MailLabels
            .Fields(created)
            .Select(pair => new FieldChange(pair.Key, null, pair.Value))
            .Append(new("Gmail label", null, created.Id));
        await history.Record("mail_label_create", new($"gmail label={created.Id}", null), fields);
        return created.Id;
    }
}
