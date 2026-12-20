using Microsoft.Extensions.Configuration;

namespace Querify.Tools.Migration.Configuration;

internal static class MigrationsConfiguration
{
    public static IConfiguration Build(string? solutionRoot)
    {
        var builder = new ConfigurationBuilder();
        if (solutionRoot != null)
        {
            var path = Path.Combine(solutionRoot, "dotnet", "Querify.Tools.Seed", "appsettings.json");
            builder.AddJsonFile(path, optional: true);
        }

        return builder.AddEnvironmentVariables().Build();
    }
}
