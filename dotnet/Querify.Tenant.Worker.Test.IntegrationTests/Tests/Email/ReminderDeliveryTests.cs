using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Common.EntityFramework.Tenant.Enums;
using Querify.Tenant.Worker.Business.Email.Abstractions;
using Querify.Tenant.Worker.Business.Email.Commands.ProcessEmailOutboxBatch;
using Querify.Tenant.Worker.Business.Email.Commands.SendEmailOutbox;
using Querify.Tenant.Worker.Business.Email.Options;
using Querify.Tenant.Worker.Test.IntegrationTests.Helpers;
using Xunit;

namespace Querify.Tenant.Worker.Test.IntegrationTests.Tests.Email;

public sealed class ReminderDeliveryTests
{
    private sealed class Capture : ISystemEmailTransport
    {
        public List<Guid> Delivered { get; } = [];
        public Task SendAsync(EmailOutbox message, CancellationToken token)
        {
            Delivered.Add(message.Id);
            return Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData("valid")]
    [InlineData("expired")]
    [InlineData("disabled")]
    [InlineData("revoked")]
    [InlineData("changed-email")]
    [InlineData("inactive")]
    [InlineData("pending-invitation")]
    [InlineData("different-member")]
    public async Task SendsOnceOnlyToCurrentMembership(string scenario)
    {
        using var fixture = TestContext.Create();
        var db = fixture.DbContext;
        var owner = TestContext.AddMember(db);
        var reminder = new EmailOutbox
        {
            Id = Guid.NewGuid(), TenantUserId = owner.Id, Subject = "Reminder", HtmlBody = "Reminder",
            RecipientEmail = owner.User.Email, ExpiresDateUtc = DateTime.UtcNow.AddHours(scenario == "expired" ? -1 : 1)
        };
        db.EmailOutboxes.Add(reminder);
        await db.SaveChangesAsync();
        if (scenario == "changed-email") owner.User.Email = "other@example.test";
        if (scenario == "inactive") owner.Tenant.IsActive = false;
        if (scenario == "revoked") owner.IsDeleted = true;
        if (scenario == "pending-invitation") owner.User.ExternalId = null;
        if (scenario == "different-member") reminder.RecipientEmail = TestContext.AddMember(db).User.Email;
        await db.SaveChangesAsync();

        var capture = new Capture();
        var options = new EmailProcessingOptions
        {
            PlanningRemindersEnabled = scenario != "disabled"
        };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(db);
        services.AddSingleton<ISystemEmailTransport>(capture);
        services.AddSingleton<IOptionsMonitor<EmailProcessingOptions>>(new TestOptionsMonitor<EmailProcessingOptions>(options));
        services.AddMediatR(c => c.RegisterServicesFromAssemblyContaining<SendEmailOutboxCommandHandler>());
        using var provider = services.BuildServiceProvider();
        var handler = ActivatorUtilities.CreateInstance<ProcessEmailOutboxBatchCommandHandler>(provider);
        await handler.Handle(new(), default);
        await handler.Handle(new(), default);
        if (scenario == "valid") Assert.Equal(reminder.Id, Assert.Single(capture.Delivered));
        else Assert.Empty(capture.Delivered);
        var mail = await db.EmailOutboxes.AsNoTracking().SingleAsync();
        Assert.Equal(scenario switch
        {
            "disabled" => ControlPlaneMessageStatus.Pending,
            "valid" => ControlPlaneMessageStatus.Completed,
            _ => ControlPlaneMessageStatus.Failed
        }, mail.Status);
    }
}
