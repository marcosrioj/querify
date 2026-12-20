using Querify.Common.EntityFramework.Tenant;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Querify.Tools.Seed.Abstractions;
using Querify.Tools.Seed.Configuration;
using Querify.Tools.Seed.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Querify.Tools.Seed.Application;

public sealed class SeedRunner(
    IConfiguration configuration,
    IConsoleAdapter console,
    IDbContextFactory dbContextFactory,
    ITenantSeedService tenantSeeder,
    IQnASeedService qnaSeeder,
    IBigDataSeedService bigDataSeeder,
    IBillingSeedService billingSeeder,
    ICleanupService cleanupService,
    SeedCounts counts)
    : ISeedRunner
{
    public async Task<int> Run()
    {
        var settings = SeedSettings.From(configuration);
        var bigDataSettings = BigDataSeedSettings.From(configuration);
        console.WriteLine($"Using TenantDb and Integrations: {FormatConnectionInfo(settings.TenantConnectionString)}");
        console.WriteLine($"Using QnADb: {FormatConnectionInfo(settings.QnAConnectionString)}");
        console.WriteLine($"Using PlanningDb: {FormatConnectionInfo(settings.PlanningConnectionString)}");

        var action = PromptAction(console);
        if (action is null)
        {
            console.WriteLine("Invalid seed action.");
            return 1;
        }

        if (action == SeedAction.Exit)
        {
            return 0;
        }

        // Maintenance does not need a user workspace. Open only the contexts being reset.
        var setup = new SeedSessionService(Guid.Empty, Guid.Empty);
        if (action is SeedAction.CleanAllOnly or SeedAction.CleanQnAOnly or SeedAction.CleanBigDataOnly
            or SeedAction.CleanPlanningOnly or SeedAction.CleanIntegrationsOnly or SeedAction.CleanTenantOnly)
        {
            Clean(action.Value, settings, setup, bigDataSettings);
            return 0;
        }

        using var tenant = dbContextFactory.CreateTenantDbContext(settings.TenantConnectionString, configuration, setup);
        using var integrations = dbContextFactory.CreateIntegrationsDbContext(settings.TenantConnectionString, setup);
        await tenant.Database.MigrateAsync();
        await integrations.Database.MigrateAsync();

        // Publish routes only once all stores are ready. Existing workspaces keep their
        // previous routes if provisioning the configured Planning or QnA target fails.
        using var transaction = tenant.Database.BeginTransaction();
        var replace = action == SeedAction.CleanAndSeedRealistic;
        if (replace) cleanupService.CleanTenantDb(tenant);
        var workspace = tenantSeeder.EnsureEssentialData(tenant, settings, counts);
        var owner = new SeedSessionService(workspace.OwnerId, workspace.TenantId);
        using var qna = dbContextFactory.CreateQnADbContext(settings.QnAConnectionString, owner);
        using var planning = dbContextFactory.CreatePlanningDbContext(settings.PlanningConnectionString, owner);
        await qna.Database.MigrateAsync();
        await planning.Database.MigrateAsync();
        if (replace)
        {
            cleanupService.CleanQnADb(qna);
            cleanupService.CleanPlanningDb(planning);
            cleanupService.CleanIntegrationsDb(integrations);
        }

        transaction.Commit();
        console.WriteLine($"Essential seed complete. Workspace {workspace.TenantId}, owner {workspace.OwnerId}.");
        console.WriteLine("Tenant, QnA, Planning and Integrations schemas ensured.");

        if (action == SeedAction.SeedEssentialOnly) return 0;
        if (action == SeedAction.SeedBigData)
            return SeedBigData(qna, workspace.TenantId, bigDataSettings);

        if (await PlanningSeedService.SeedIfEmpty(planning, workspace.TimeZone))
            console.WriteLine("Planning samples created for the seed owner.");
        else
            console.WriteLine("Existing Planning data preserved.");
        return SeedRealistic(tenant, qna, settings, workspace);
    }

    private void Clean(SeedAction action, SeedSettings settings, SeedSessionService session,
        BigDataSeedSettings bigDataSettings)
    {
        if (action is SeedAction.CleanQnAOnly or SeedAction.CleanBigDataOnly or SeedAction.CleanAllOnly)
        {
            using var qna = dbContextFactory.CreateQnADbContext(settings.QnAConnectionString, session);
            qna.Database.Migrate();
            qna.Database.SetCommandTimeout(bigDataSettings.CommandTimeoutSeconds);
            if (action == SeedAction.CleanBigDataOnly)
                cleanupService.CleanBigDataQnADb(qna);
            else
                cleanupService.CleanQnADb(qna);
        }
        if (action is SeedAction.CleanPlanningOnly or SeedAction.CleanAllOnly)
        {
            using var planning = dbContextFactory.CreatePlanningDbContext(settings.PlanningConnectionString, session);
            planning.Database.Migrate();
            cleanupService.CleanPlanningDb(planning);
        }
        if (action is SeedAction.CleanIntegrationsOnly or SeedAction.CleanAllOnly)
        {
            using var integrations = dbContextFactory.CreateIntegrationsDbContext(settings.TenantConnectionString, session);
            integrations.Database.Migrate();
            cleanupService.CleanIntegrationsDb(integrations);
        }
        if (action is SeedAction.CleanTenantOnly or SeedAction.CleanAllOnly)
        {
            using var tenant = dbContextFactory.CreateTenantDbContext(settings.TenantConnectionString, configuration, session);
            tenant.Database.Migrate();
            cleanupService.CleanTenantDb(tenant);
        }
        console.WriteLine("Selected data cleared.");
    }

    private int SeedRealistic(TenantDbContext tenantDb, QnADbContext qnaDb, SeedSettings settings, EssentialSeedResult workspace)
    {
        if (!qnaSeeder.HasData(qnaDb) ||
            Confirm(console, "QnA database already has data. Append realistic seed data?"))
        {
            qnaSeeder.Seed(qnaDb, workspace.TenantId, counts);
            console.WriteLine("Realistic QnA seed complete.");
        }

        if (billingSeeder.HasBillingData(tenantDb, workspace.TenantId) &&
            !Confirm(console, "Billing seed data already exists. Re-seed billing scenarios?"))
        {
            return 0;
        }

        billingSeeder.SeedBillingData(tenantDb, workspace, settings.QnAConnectionString);
        console.WriteLine("Billing seed data seeded for tenant-001 plus 5 demo billing scenarios.");
        return 0;
    }

    private int SeedBigData(QnADbContext qnaDb, Guid tenantId, BigDataSeedSettings bigDataSettings)
    {
        qnaDb.Database.SetCommandTimeout(bigDataSettings.CommandTimeoutSeconds);
        if (bigDataSeeder.HasData(qnaDb))
        {
            if (!Confirm(console, "Seed Big Data already exists. Clean and re-seed it?"))
            {
                return 0;
            }

            cleanupService.CleanBigDataQnADb(qnaDb);
            console.WriteLine("Existing Seed Big Data rows cleaned.");
        }

        console.WriteLine(
            $"Seeding Big Data: {bigDataSettings.QuestionCount:N0} questions, {bigDataSettings.AnswerCount:N0} answers, {bigDataSettings.ActivityCount:N0} interactions, about {bigDataSettings.EstimatedRowCount:N0} total rows.");
        bigDataSeeder.Seed(qnaDb, tenantId, bigDataSettings);
        console.WriteLine("Seed Big Data complete.");
        return 0;
    }

    private static string FormatConnectionInfo(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        return $"Host={builder.Host};Port={builder.Port};Database={builder.Database};Username={builder.Username}";
    }

    private static bool Confirm(IConsoleAdapter console, string message)
    {
        console.Write($"{message} (y/N): ");
        var input = console.ReadLine();
        return string.Equals(input, "y", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(input, "yes", StringComparison.OrdinalIgnoreCase);
    }

    private static SeedAction? PromptAction(IConsoleAdapter console)
    {
        (SeedAction Action, string Label)[] menu =
        [
            (SeedAction.Exit, "Exit"),
            (SeedAction.SeedRealistic, "Seed QnA, Planning and billing samples"),
            (SeedAction.SeedEssentialOnly, "Seed essential tenant data, module routes and schemas"),
            (SeedAction.SeedBigData, "Seed QnA performance data"),
            (SeedAction.CleanAndSeedRealistic, "Clear all data and seed QnA, Planning and billing samples"),
            (SeedAction.CleanBigDataOnly, "Clear QnA performance data only"),
            (SeedAction.CleanTenantOnly, "Clear Tenant data only"),
            (SeedAction.CleanQnAOnly, "Clear QnA data only"),
            (SeedAction.CleanAllOnly, "Clear Tenant, QnA, Planning and Integrations data"),
            (SeedAction.CleanPlanningOnly, "Clear Planning data only"),
            (SeedAction.CleanIntegrationsOnly, "Clear Integrations data only")
        ];
        console.WriteLine("Select action:");
        for (var i = 0; i < menu.Length; i++)
            console.WriteLine($"{i}) {menu[i].Label}");
        console.Write("Choice: ");
        return int.TryParse(console.ReadLine(), out var choice) && choice >= 0 && choice < menu.Length
            ? menu[choice].Action
            : null;
    }

    private enum SeedAction
    {
        SeedRealistic = 1,
        SeedEssentialOnly = 6,
        SeedBigData = 11,
        CleanAndSeedRealistic = 16,
        CleanBigDataOnly = 21,
        CleanTenantOnly = 26,
        CleanQnAOnly = 31,
        CleanAllOnly = 36,
        CleanPlanningOnly = 41,
        CleanIntegrationsOnly = 46,
        Exit = 51
    }
}
