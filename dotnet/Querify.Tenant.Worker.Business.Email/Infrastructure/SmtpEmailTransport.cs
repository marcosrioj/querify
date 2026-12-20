using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.Options;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Tenant.Worker.Business.Email.Abstractions;
using Querify.Tenant.Worker.Business.Email.Options;

namespace Querify.Tenant.Worker.Business.Email.Infrastructure;

internal sealed class SmtpEmailTransport(IOptions<SystemEmailOptions> options) : ISystemEmailTransport
{
    public async Task SendAsync(EmailOutbox message, CancellationToken token)
    {
        var smtp = options.Value;
        var sender = new MailAddress(smtp.FromAddress, smtp.FromName);
        using var mail = new MailMessage(sender, new MailAddress(message.RecipientEmail))
        {
            Subject = message.Subject, SubjectEncoding = Encoding.UTF8,
            Body = message.TextBody ?? "", BodyEncoding = Encoding.UTF8
        };
        mail.Headers.Add("Message-ID", $"<{message.Id:N}@{sender.Host}>");
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
            message.HtmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));
        using var client = new SmtpClient(smtp.Host, smtp.Port)
        {
            DeliveryMethod = SmtpDeliveryMethod.Network,
            EnableSsl = smtp.EnableSsl,
            UseDefaultCredentials = false
        };
        if (!string.IsNullOrEmpty(smtp.Username))
            client.Credentials = new NetworkCredential(smtp.Username, smtp.Password);

        await client.SendMailAsync(mail, token);
    }
}
