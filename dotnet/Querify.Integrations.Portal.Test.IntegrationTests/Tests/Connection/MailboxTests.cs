using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.TaskItem.Abstractions;
using Xunit;

namespace Querify.Integrations.Portal.Test.IntegrationTests.Tests.Connection;

public sealed class MailboxTests : IDisposable
{
    private const string Original = "Could we review the quarterly plan?\nThe file is attached.";
    private const string Csv = "name,total\nSample,2\n";
    private readonly IntegrationFixture fixture;
    private readonly IServiceScope scope;
    private readonly IMailService mail;
    private readonly PlanningDbContext db;
    private readonly List<(string Route, string Body)> calls = [];
    private object draftMessage = Full("d1", "Plan", "Draft text.", false, replyHeader: null);

    public MailboxTests()
    {
        fixture = new IntegrationFixture { Mailbox = Respond };
        scope = fixture.SessionScope(fixture.First, fixture.Owner);
        mail = scope.ServiceProvider.GetRequiredService<IMailService>();
        db = scope.ServiceProvider.GetRequiredService<PlanningDbContext>();
    }

    public void Dispose()
    {
        scope.Dispose();
        fixture.Dispose();
    }

    private async Task Connect()
    {
        await mail.ConfigureGoogle(IntegrationFixture.Google, default);
        Assert.True(await mail.CompleteGmail(await IntegrationFlowTests.Begin(mail), default));
    }

    private async Task<HttpResponseMessage> Respond(HttpRequestMessage request, CancellationToken token)
    {
        var route = request.Method.Method + " " + request.RequestUri!.AbsolutePath.Replace("/gmail/v1/users/me", "");
        var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(token);
        calls.Add((route, body));
        object? response = route switch
        {
            "GET /messages" => new { messages = new[] { new { id = "m1", threadId = "threadm1" } } },
            "GET /messages/m1" => Full("m1"),
            "GET /messages/m1/attachments/att-1" => new { data = Url(Csv), size = Csv.Length },
            "GET /threads/threadm1" => new { id = "threadm1", messages = new[] { Full("m1") } },
            "POST /upload/messages/send" => new { id = "sent1", threadId = "threadm1" },
            "POST /upload/drafts" or "PUT /upload/drafts/r-7" => new { id = "r-7" },
            "GET /drafts/r-7" => new { id = "r-7", message = draftMessage },
            "POST /drafts/send" => new { id = "sent3", threadId = "threadd1" },
            "GET /labels" => new { labels = new[] { new { id = "Label_8", name = "Projects", type = "user" } } },
            "GET /labels/Label_8" or "POST /labels" => new { id = "Label_8", name = "Projects", type = "user" },
            "PATCH /labels/Label_8" => new { id = "Label_8", name = "Plans", type = "user" },
            "POST /messages/m1/modify" or "POST /messages/m1/trash" => new { id = "m1" },
            "POST /threads/threadm1/untrash" => new { id = "threadm1" },
            "DELETE /drafts/r-7" or "DELETE /labels/Label_8" => null,
            _ => throw new InvalidOperationException(route)
        };
        return response == null ? new(HttpStatusCode.NoContent) :
            new(HttpStatusCode.OK) { Content = JsonContent.Create(response) };
    }

    [Fact]
    public async Task SearchAndReadMessagesThreadsAndAttachmentsWithoutSavingContent()
    {
        await Connect();
        var results = await mail.Search(new("from:sender@example.test", ["INBOX"], Limit: 5), default);
        Assert.Equal("Quarterly plan", Assert.Single(results.Messages).Subject);
        Assert.Equal(Original, (await mail.GetMessage("m1", default)).Body);
        Assert.Single((await mail.GetThread("threadm1", default)).Messages);
        Assert.Equal(Csv, (await mail.GetAttachment("m1", "1", default)).Text);
        Assert.Empty(db.Activities);
    }

    [Fact]
    public async Task ReplyAllLinksTaskWithoutQuotedTextAndForwardIncludesOriginalFile()
    {
        await Connect();
        var task = await scope.ServiceProvider.GetRequiredService<ITaskItemService>()
            .Create(new("inbox", "Sample task", "", null, false), default);
        await mail.Reply(new("m1", "Thursday works.", ReplyAll: true, ListId: "inbox", TaskId: task.ToString()), default);
        Assert.Contains("To: sender@example.test, colleague@example.test", calls[^1].Body);
        Assert.Contains("In-Reply-To: <original-1@example.test>", calls[^1].Body);
        var reply = db.Activities.Single(a => a.Action == "mail_reply");
        Assert.Equal(task, reply.RecordId);
        Assert.Contains("Thursday works.", reply.Details);
        Assert.DoesNotContain("quarterly plan?", reply.Details);
        await mail.Forward(new("m1", ["next@example.test"], "For review."), default);
        Assert.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes(Csv)), calls[^1].Body);
        Assert.Contains("plan.csv", db.Activities.Single(a => a.Action == "mail_forward").Details);
    }

    [Fact]
    public async Task DraftChangesKeepBeforeAndAfterTextInPrivateHistory()
    {
        await Connect();
        var id = await mail.CreateDraft(new("Draft text.", "Plan", ["first@example.test"]), default);
        Assert.True(await mail.UpdateDraft(id, new("Edited text.", To: ["first@example.test"]), default));
        Assert.Contains("Draft text. → Edited text.", db.Activities.Single(a => a.Action == "mail_draft_update").Details);
        Assert.Equal("sent3", await mail.SendDraft(new(id), default));
        Assert.True(await mail.DeleteDraft(new(id), default));
        Assert.Equal(4, db.Activities.Count());
    }

    [Fact]
    public async Task PastedQuotesStayInTheDraftAndOutOfTheHistory()
    {
        await Connect();
        const string body = "Reply\r\n> Earlier private text";
        await mail.CreateDraft(new(body, "Plan", ["first@example.test"]), default);
        Assert.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes(body)), calls[^1].Body);
        Assert.DoesNotContain("Earlier private text", db.Activities.Single().Details);
    }

    [Theory]
    [InlineData("Earlier private text", "References", "text/plain")]
    [InlineData("Earlier private text", "In-Reply-To", "text/plain")]
    [InlineData("Reply\n  > Earlier private text", null, "text/plain")]
    [InlineData("-----Original Message-----\nEarlier private text", null, "text/plain")]
    [InlineData("<blockquote>Earlier private text</blockquote>", null, "text/html")]
    public async Task DraftHistoryOmitsQuotedBodiesWithoutChangingMailboxReads(
        string body, string? replyHeader, string mimeType)
    {
        draftMessage = Full("d1", "Plan", body, false, replyHeader, mimeType);
        await Connect();
        var original = (await mail.GetDraft("r-7", default)).Message.Body;
        Assert.Contains("Earlier private text", original);
        Assert.True(await mail.UpdateDraft("r-7", new(original!, To: ["first@example.test"]), default));
        Assert.Equal("sent3", await mail.SendDraft(new("r-7"), default));
        Assert.True(await mail.DeleteDraft(new("r-7"), default));
        Assert.Equal(3, db.Activities.Count());
        Assert.All(db.Activities, entry => Assert.DoesNotContain("Earlier private text", entry.Details));
    }

    [Fact]
    public async Task ManageLabelsAndMoveToTrashWithoutPermanentlyDeletingMessages()
    {
        await Connect();
        var label = await mail.CreateLabel(new("Projects"), default);
        Assert.True(await mail.Modify(new(["m1"], Read: true, Starred: true, Archived: true, AddLabelIds: [label]), default));
        Assert.Contains("STARRED", calls[^1].Body);
        Assert.Contains("UNREAD", calls[^1].Body);
        Assert.True(await mail.UpdateLabel(label, new("Plans"), default));
        Assert.True(await mail.DeleteLabel(label, default));
        await Assert.ThrowsAsync<ApiErrorException>(() => mail.DeleteLabel("INBOX", default));
        Assert.True(await mail.Trash(new(true, MessageId: "m1"), default));
        Assert.True(await mail.Trash(new(false, ThreadId: "threadm1"), default));
        Assert.DoesNotContain(calls, call => call.Route.StartsWith("DELETE /messages", StringComparison.Ordinal));
    }

    private static string Url(string text) => Base64UrlEncoder.Encode(Encoding.UTF8.GetBytes(text));

    private static object Full(
        string id,
        string subject = "Quarterly plan",
        string body = Original,
        bool attachment = true,
        string? replyHeader = "References",
        string mimeType = "text/plain"
    )
    {
        var headers = new[]
        {
            new { name = "From", value = "Sender <sender@example.test>" },
            new { name = "To", value = "owner@example.test, colleague@example.test" },
            new { name = "Cc", value = "cc@example.test" },
            new { name = "Subject", value = subject },
            new { name = "Date", value = "Tue, 14 Dec 2026 09:00:00 -0800" },
            new { name = "Message-ID", value = "<original-1@example.test>" },
            new { name = replyHeader ?? "", value = "<earlier@example.test>" },
        }.Where(header => header.name.Length != 0).ToArray();
        var text = new
        {
            partId = "0",
            mimeType,
            filename = "",
            headers = Array.Empty<object>(),
            body = new { data = Url(body), size = body.Length },
        };
        var file = new
        {
            partId = "1",
            mimeType = "text/csv",
            filename = "plan.csv",
            headers = Array.Empty<object>(),
            body = new { attachmentId = "att-1", size = Csv.Length },
        };
        return new
        {
            id,
            threadId = "thread" + id,
            labelIds = new[] { "INBOX", "UNREAD" },
            snippet = "Could we review the quarterly plan?",
            internalDate = "1797613200000",
            payload = new
            {
                partId = "",
                mimeType = "multipart/mixed",
                filename = "",
                headers,
                body = new { size = 0 },
                parts = attachment ? new object[] { text, file } : [text],
            },
        };
    }
}
