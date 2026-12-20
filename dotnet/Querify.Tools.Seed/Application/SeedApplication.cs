using Querify.Tools.Seed.Abstractions;
using Querify.Tools.Seed.Configuration;
using Querify.Tools.Seed.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace Querify.Tools.Seed.Application;

public sealed class SeedApplication
{
    private readonly ISeedRunner _runner;

    private SeedApplication(ISeedRunner runner)
    {
        _runner = runner;
    }

    public Task<int> Run()
    {
        return _runner.Run();
    }

    public static SeedApplication Build()
    {
        var configuration = BuildConfiguration();
        var console = new ConsoleAdapter();
        var dbContextFactory = new DbContextFactory();
        var tenantSeeder = new TenantSeedService();
        var qnaSeeder = new QnASeedService();
        var bigDataSeeder = new BigDataSeedService();
        var billingSeeder = new BillingSeedService();
        var cleanupService = new CleanupService();
        var counts = SeedCounts.Default;

        var runner = new SeedRunner(
            configuration,
            console,
            dbContextFactory,
            tenantSeeder,
            qnaSeeder,
            bigDataSeeder,
            billingSeeder,
            cleanupService,
            counts);

        return new SeedApplication(runner);
    }

    private static IConfiguration BuildConfiguration()
    {
        return new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();
    }
}
