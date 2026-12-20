using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using System.Globalization;
using Querify.Integrations.Portal.Business.Mail.BusinessRules;
using Querify.Integrations.Portal.Business.Mail.Compose;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Projections;
using Querify.Planning.Portal.Business.TaskItem.Abstractions;
using Querify.Planning.Portal.Business.Calendar.Abstractions;
using Querify.Planning.Portal.Business.Activity.Abstractions;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;

namespace Querify.Integrations.Portal.Business.Mail.Recording;

// Link a mail action to the task or event it concerns, so that it appears in that record's history.
// The linked record is read first, which also confirms it exists before anything changes at Gmail.
internal sealed class MailHistory(ITaskItemService tasks, ICalendarService calendar, IActivityService log,
    IHttpContextAccessor context)
{
    public sealed record Link(string Target, FieldChange? Linked, Guid? Id = null, string Kind = "mail");

    public async Task<Link> Open(
        string? listId,
        string? taskId,
        string? eventId,
        string fallback,
        CancellationToken ct
    )
    {
        if (taskId != null)
        {
            if (!Guid.TryParse(taskId, out var id)) throw new ApiErrorException("invalid_mail", 422);
            var task = await tasks.GetById(id, ct);
            if (task.ListId != listId) throw new ApiErrorException("invalid_mail", 422);
            return new($"list={listId} task={taskId}", new FieldChange("Linked task", null, task.Title), id, "task");
        }
        if (eventId != null)
        {
            if (!Guid.TryParse(eventId, out var id)) throw new ApiErrorException("invalid_mail", 422);
            var item = await calendar.GetById(id, ct);
            return new($"event={eventId}", new FieldChange("Linked event", null, item.Title), id, "event");
        }
        return new(fallback, null);
    }

    // Planning history is scoped to this user in this tenant. Never store attachment contents
    // or the quoted part of a reply. Preserve the Gmail result if the history write fails.
    public async Task Record(string action, Link link, IEnumerable<FieldChange> fields)
    {
        var changes = fields.Where(f => f.Before != f.After).Select(f =>
            $"{f.Field}: {PrivateMailText.Protect(f.Before)} → {PrivateMailText.Protect(f.After)}");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var details = string.Join("\n", changes.Prepend(PrivateMailText.Protect(link.Target)));
        var request = context.HttpContext;
        try
        {
            await log.Add(link.Id, link.Kind, PrivateMailText.Protect(link.Linked?.After ?? "Gmail"), "gmail",
                action, details, deadline.Token, request?.Items["McpInteractionId"] as Guid?);
        }
        catch (Exception e) when (e is ApiErrorException or DbException or DbUpdateException or TimeoutException
                                  or OperationCanceledException or IOException)
        {
            if (request is { Response.HasStarted: false })
                request.Response.Headers["Querify-Activity"] = "unconfirmed";
        }
    }

    public static string? Recipients(IEnumerable<string> addresses)
    {
        var list = string.Join(", ", addresses);
        return list.Length == 0 ? null : list;
    }

    public static string? Files(IEnumerable<MailRules.Attachment> files)
    {
        var list = string.Join(
            "; ",
            files.Select(file =>
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{file.FileName} ({file.ContentType}, {file.Data.Length:N0} bytes)"
                )
            )
        );
        return list.Length == 0 ? null : list;
    }

    // Names, types and sizes of the files on a message read from Gmail.
    public static string? PartFiles(GoogleMail.Part? payload)
    {
        var list = string.Join(
            "; ",
            MailProjection
                .AttachmentParts(payload)
                .Select(part =>
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"{MailCompose.SafeName(part.Filename!)} ({MailProjection.ContentType(part)}, {part.Body!.Size:N0} bytes)"
                    )
                )
        );
        return list.Length == 0 ? null : list;
    }

    // Omit the body if it contains quote markers, including quotes pasted into a new draft.
    public static string? DraftBody(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            var value = line.TrimStart();
            if (value.StartsWith(">") || value.StartsWith("-----Original Message-----", StringComparison.OrdinalIgnoreCase)
                || value.StartsWith("---------- Forwarded message ---------", StringComparison.OrdinalIgnoreCase))
                return null;
        }
        return text;
    }

    // The recorded view of a draft at Gmail, for comparison with a change.
    public static Dictionary<string, string?> Snapshot(GoogleMail.Message message)
    {
        var payload = message.Payload;
        return new()
        {
            ["To"] = Recipients(MailCompose.Addresses(MailMime.Find(payload, "To"))),
            ["Cc"] = Recipients(MailCompose.Addresses(MailMime.Find(payload, "Cc"))),
            ["Bcc"] = Recipients(MailCompose.Addresses(MailMime.Find(payload, "Bcc"))),
            ["Subject"] = MailCompose.Line(MailMime.Find(payload, "Subject")),
            ["Body"] = DraftBody(MailMime.StandaloneDraftText(payload)),
            ["Attachments"] = PartFiles(payload),
        };
    }

    // The fields every outgoing message records, in the order mail_send uses.
    public static List<FieldChange> Outgoing(
        string from,
        string[] to,
        string[] cc,
        string[] bcc,
        string subject,
        string body,
        IEnumerable<MailRules.Attachment> files
    )
    {
        var fields = new List<FieldChange>
        {
            new("From", null, from),
            new("To", null, Recipients(to)),
            new("Cc", null, Recipients(cc)),
            new("Bcc", null, Recipients(bcc)),
            new("Subject", null, subject),
            new("Body", null, body.Length == 0 ? null : body),
        };
        if (Files(files) is { } names)
        {
            // Record each file's name, type and size. Attachment content never enters the activity log.
            fields.Add(new("Attachments", null, names));
        }
        return fields;
    }
}
