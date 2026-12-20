using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Sync;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Querify.Integrations.Portal.Test.IntegrationTests.Tests.Mail;

public sealed class MailTriageTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);
    private static string Output(
        string decision,
        string title = "",
        string? date = null,
        string? start = null,
        string? end = null,
        string notes = "",
        string? location = null
    ) =>
        System.Text.Json.JsonSerializer.Serialize(
            new Dictionary<string, string?>
            {
                ["decision"] = decision,
                ["reason"] = "Synthetic reason.",
                ["title"] = title,
                ["notes"] = notes,
                ["date"] = date,
                ["start_time"] = start,
                ["end_time"] = end,
                ["location"] = location,
            }
        );

    [Fact]
    public void ParseAcceptsOnlyBoundedDecisions()
    {
        var task = MailTriage.Parse(Output("task", "Pay the sample bill", "2026-12-24"), Today);
        Assert.Equal(("task", new DateOnly(2026, 12, 24)), (task.Kind, task.Date));
        Assert.Null(MailTriage.Parse(Output("task", "Old date", "2020-01-01"), Today).Date);
        var timed = MailTriage.Parse(Output("event", "Sample visit", "2026-12-21", "09:30", "10:15"), Today);
        Assert.Equal((new TimeOnly(9, 30), new TimeOnly(10, 15)), (timed.Start, timed.End));
        Assert.Null(MailTriage.Parse(Output("event", "All day", "2026-12-21", null, "10:00"), Today).End);
        var ignored = MailTriage.Parse(Output("ignore", "ignored title"), Today);
        Assert.Equal(("ignore", ""), (ignored.Kind, ignored.Title));

        string[] invalid =
        [
            "not json",
            "[]",
            Output("archive", "x"),
            Output("task", ""),
            Output("task", "Bad date", "24/12/2026"),
            Output("event", "No date"),
            Output("event", "Too old", "2026-12-01"),
            Output("event", "Too far", "2030-01-01"),
            Output("event", "Bad time", "2026-12-21", "9am"),
        ];
        foreach (var json in invalid)
        {
            Assert.Equal(
                "openai_invalid_output",
                Assert.Throws<ApiErrorException>(() => MailTriage.Parse(json, Today)).Message
            );
        }
    }

    [Fact]
    public void EventIdsAreStableAndInstantsSurviveDaylightSaving()
    {
        var id = MailTriage.EventId("abc123");
        Assert.Equal(id, MailTriage.EventId("abc123"));
        Assert.NotEqual(id, MailTriage.EventId("abc124"));
        Assert.Matches("^[0-9a-f]{32}$", id);
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        // 02:30 does not exist on the spring change. The next valid local time is 03:00 EDT.
        Assert.Equal(
            new DateTimeOffset(2027, 3, 14, 7, 0, 0, TimeSpan.Zero),
            MailTriage.Instant(new DateOnly(2027, 3, 14), new TimeOnly(2, 30), zone)
        );
        Assert.Equal(
            new DateTimeOffset(2026, 12, 21, 14, 30, 0, TimeSpan.Zero),
            MailTriage.Instant(new DateOnly(2026, 12, 21), new TimeOnly(9, 30), zone)
        );
    }

}
