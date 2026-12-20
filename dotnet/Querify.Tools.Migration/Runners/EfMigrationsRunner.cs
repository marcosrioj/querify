using System.Diagnostics;
using Querify.Common.EntityFramework.Tenant;
using Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext;
using Querify.Models.Common.Enums;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.QnA.Common.Persistence.QnADb.DbContext;

namespace Querify.Tools.Migration.Runners;

internal static class EfMigrationsRunner
{
    public static int AddMigration(string solutionRoot, string migrationName, ModuleEnum module)
    {
        var context = module switch
        {
            ModuleEnum.Tenant => typeof(TenantDbContext),
            ModuleEnum.QnA => typeof(QnADbContext),
            ModuleEnum.Planning => typeof(PlanningDbContext),
            ModuleEnum.Integrations => typeof(IntegrationsDbContext),
            _ => throw new InvalidOperationException($"Migrations are not supported for {module}.")
        };

        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = solutionRoot,
            ArgumentList =
            {
                "ef", "migrations", "add", migrationName,
                "--context", context.Name,
                "--project", Path.Combine("dotnet", context.Assembly.GetName().Name!),
                "--startup-project", Path.Combine("dotnet", "Querify.Tools.Migration")
            }
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start dotnet ef.");
        process.WaitForExit();
        return process.ExitCode;
    }
}
