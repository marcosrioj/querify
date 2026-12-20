# Migration tool

`Querify.Tools.Migration` applies pending EF Core migrations and runs design-time scaffolding for one selected context. The initial migrations in this repository target **new databases**. For a fresh local installation, [seed option 2](seed-tool.md) provisions the databases, applies the migrations and creates the required routes.

## Context ownership

| Menu | Module | Context | Target for database updates |
|---|---|---|---|
| 1 | QnA | `QnADbContext` | QnA primary tenant databases and the current QnA route |
| 2 | Planning | `PlanningDbContext` | Planning primary tenant databases and the current Planning route, with a separate `planning` schema |
| 3 | Integrations | `IntegrationsDbContext` | The `integrations` schema in TenantDb |
| 4 | Tenant | `TenantDbContext` | The control-plane database, TenantDb |

Run the commands from the repository root. Environment variables override `dotnet/Querify.Tools.Seed/appsettings.json` when that file is present. Set `ConnectionStrings__TenantDb` explicitly when targeting a different control plane. Each PostgreSQL connection must specify a database name. Use the same `DataProtection__KeyRingPath` as the services that stored the module routes. The database addresses stored by the seed must resolve in the environment running the tool.

Run `dotnet run --project dotnet/Querify.Tools.Migration` without arguments for the interactive menu. Choose a module above and then **1** for `migrations-add` or **2** for `database-update`. Only the first command asks for a migration name. CLI mode requires both `--module` and `--command`.

## Apply migrations

For a new deployment without local seed data, initialize Tenant first. Integrations shares that database and maintains its own migration history. Neither command requires workspace routes.

```sh
dotnet run --project dotnet/Querify.Tools.Migration -- --module Tenant --command database-update
dotnet run --project dotnet/Querify.Tools.Migration -- --module Integrations --command database-update
```

Provision the appropriate primary and current module routes in the control plane before running QnA or Planning updates.

```sh
dotnet run --project dotnet/Querify.Tools.Migration -- --module QnA --command database-update
dotnet run --project dotnet/Querify.Tools.Migration -- --module Planning --command database-update
```

The tool reads the current route and all primary tenant routes for the selected module in one query. Soft-deleted rows are excluded. Each distinct host, port, database and search path is updated once, even when multiple workspaces share it. The tool decrypts and validates these routes before applying updates. An empty target list, an unreadable route or a missing database name fails the command. The QnA and Planning design-time settings cannot substitute for a missing workspace route.

EF Core creates a missing database if the PostgreSQL identity has permission. Existing databases require permissions to apply pending schema changes. Check the target count and exit status. A failure stops the run. Databases updated earlier keep their changes. Correct the failure and rerun the same command to resume from each context’s migration history.

The Migration tool applies `database-update` through EF Core directly. It does not require the separate `dotnet-ef` tool. The following alternative command for a specific Tenant database uses the [EF CLI prerequisite](#generate-an-explicitly-requested-migration).

```sh
dotnet ef database update --context TenantDbContext --project dotnet/Querify.Common.EntityFramework.Tenant --startup-project dotnet/Querify.Tools.Migration
```

## Generate an explicitly requested migration

The generator starts `dotnet ef migrations add`. Check `dotnet ef --version` from the repository root. If needed, install a compatible EF Core 10 CLI with `dotnet tool install --global dotnet-ef --version "10.*"` and ensure the tools directory is on your PATH. Restoring the solution alone does not install this executable.

Follow the [behavior change playbook](../../behavior-change-playbook.md). Update model configuration, ownership checks and isolation tests in the responsible project. Generate a migration only for the requested context. For example, the following command targets Planning.

```sh
dotnet run --project dotnet/Querify.Tools.Migration -- --module Planning --command migrations-add --migration-name AddExampleChange
```

The design-time factories use `ConnectionStrings__TenantDb` for Tenant and Integrations, `ConnectionStrings__QnADb` for QnA and `ConnectionStrings__PlanningDb` for Planning. An absent or blank Planning setting defaults to QnADb. Design-time construction does not query tenant records. Inspect the generated operations and validate them on a disposable database with the appropriate integration tests.
