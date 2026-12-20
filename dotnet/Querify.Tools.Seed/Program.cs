using System.Data.Common;
using System.Security.Cryptography;
using Querify.Tools.Seed.Application;

namespace Querify.Tools.Seed;

public static class Program
{
    public static async Task<int> Main()
    {
        try
        {
            return await SeedApplication.Build().Run();
        }
        catch (CryptographicException)
        {
            Console.Error.WriteLine("Cannot decrypt workspace routes. Check DataProtection__KeyRingPath.");
        }
        catch (DbException ex)
        {
            Console.Error.WriteLine($"PostgreSQL operation failed (SQLSTATE {ex.SqlState ?? "unavailable"}).");
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
        }
        return 1;
    }
}
