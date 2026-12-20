using Querify.Tools.Migration.Configuration;

namespace Querify.Tools.Migration.Prompts;

internal static class MigrationPrompt
{
    public static MigrationCliArguments Read()
    {
        Console.Write("Module (1 QnA, 2 Planning, 3 Integrations, 4 Tenant): ");
        var module = ReadValue() switch
        {
            "1" => "QnA",
            "2" => "Planning",
            "3" => "Integrations",
            "4" => "Tenant",
            var value => value
        };
        Console.Write("Command (1 migrations-add, 2 database-update): ");
        var command = ReadValue() switch
        {
            "1" => "migrations-add",
            "2" => "database-update",
            var value => value
        };
        if (command != "migrations-add")
            return MigrationCliArguments.FromValues(module, command, null);

        Console.Write("Migration name: ");
        return MigrationCliArguments.FromValues(module, command, ReadValue());
    }

    private static string ReadValue() =>
        Console.ReadLine()?.Trim() ?? throw new ArgumentException("Migration input ended.");
}
