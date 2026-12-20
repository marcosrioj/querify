using Querify.Models.Common.Enums;
using Querify.Tools.Migration.Prompts;

namespace Querify.Tools.Migration.Configuration;

internal sealed record MigrationCliArguments(ModuleEnum Module, MigrationCommand Command, string? MigrationName)
{
    public static MigrationCliArguments Parse(string[] args)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i += 2)
        {
            var option = args[i];
            if (option is not ("--module" or "--command" or "--migration-name"))
                throw new ArgumentException($"Unknown argument '{option}'.");

            if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) ||
                args[i + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Missing value for '{option}'.");

            if (!options.TryAdd(option, args[i + 1].Trim()))
                throw new ArgumentException($"Duplicate argument '{option}'.");
        }

        return FromValues(options.GetValueOrDefault("--module"), options.GetValueOrDefault("--command"),
            options.GetValueOrDefault("--migration-name"));
    }

    public static MigrationCliArguments FromValues(string? moduleName, string? commandName, string? name)
    {
        var module = moduleName?.ToLowerInvariant() switch
        {
            "tenant" => ModuleEnum.Tenant,
            "qna" => ModuleEnum.QnA,
            "planning" => ModuleEnum.Planning,
            "integrations" => ModuleEnum.Integrations,
            _ => throw new ArgumentException("Specify --module Tenant, QnA, Planning or Integrations.")
        };
        var command = commandName switch
        {
            "migrations-add" => MigrationCommand.MigrationsAdd,
            "database-update" => MigrationCommand.DatabaseUpdate,
            _ => throw new ArgumentException("Specify --command migrations-add or database-update.")
        };
        if (command == MigrationCommand.MigrationsAdd && (string.IsNullOrWhiteSpace(name) || name.StartsWith('-')))
            throw new ArgumentException("Specify --migration-name for migrations-add.");
        if (command == MigrationCommand.DatabaseUpdate && name is not null)
            throw new ArgumentException("Use --migration-name only with migrations-add.");

        return new MigrationCliArguments(module, command, name);
    }
}
