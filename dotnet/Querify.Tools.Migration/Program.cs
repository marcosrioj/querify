using System.Data.Common;
using System.Security.Cryptography;
using Querify.Tools.Migration.Configuration;
using Querify.Tools.Migration.Prompts;
using Querify.Tools.Migration.Runners;
using Querify.Tools.Migration.Utilities;

namespace Querify.Tools.Migration;

public static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            var request = args.Length == 0 ? MigrationPrompt.Read() : MigrationCliArguments.Parse(args);
            var solutionRoot = SolutionRootLocator.Find();

            if (request.Command == MigrationCommand.MigrationsAdd)
            {
                if (solutionRoot is null)
                    throw new InvalidOperationException("Unable to locate Querify.sln.");

                return EfMigrationsRunner.AddMigration(solutionRoot, request.MigrationName!, request.Module);
            }

            var configuration = MigrationsConfiguration.Build(solutionRoot);
            TenantMigrationUpdater.ApplyAll(configuration, request.Module);
            return 0;
        }
        catch (CryptographicException)
        {
            Console.Error.WriteLine("Cannot decrypt workspace routes. Check DataProtection__KeyRingPath.");
            return 1;
        }
        catch (DbException ex)
        {
            Console.Error.WriteLine($"PostgreSQL operation failed (SQLSTATE {ex.SqlState ?? "unavailable"}).");
            return 1;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}
