# Seed tool

`Querify.Tools.Seed` initializes disposable development and test databases. It can also replace or delete data. Check the displayed hosts and database names before selecting an action.

## First run

Follow [local development](local-development.md) to start PostgreSQL and choose the native or containerized runtime. For a native installation, run the following command from the repository root.

```sh
dotnet run --project dotnet/Querify.Tools.Seed
```

Choose **2**. The tool provisions databases, applies EF migrations and ensures a seed workspace, test users, memberships and one current route each for QnA and Planning. The seed workspace's primary route is QnA. The tool commits the routes after all four database contexts migrate successfully. Repeating the essential seed updates the current routes to match configuration and keeps existing Planning records and integrations. An initial essential seed leaves both modules empty. No action grants Gmail or OpenAI access.

Choose **1** for sample content. In an empty Planning account, the seed owner (`seed-user-001`) receives a list, inbox task, parent task, completed subtask and a timed event. The same application services as the Portal create records, revisions and activity in the owner's time zone. There are no sample email reminders. Another run preserves existing lists and records, including deletions. The QnA append and billing prompts are independent.

The owner can also access the five billing demo workspaces. A workspace with existing members keeps its membership. This makes it possible to verify that private Planning data and integration settings stay in their original workspace when switching. Seed identities are synthetic. Real provider sign-in and credential copying require a signed-in account with active memberships. Follow the [integration guide](../../integrations/gmail-openai.md).

## Configuration

Environment variables override `dotnet/Querify.Tools.Seed/appsettings.json`.

| Setting | Use |
|---|---|
| `ConnectionStrings__TenantDb` | Required control-plane connection. Integrations also uses this database. |
| `ConnectionStrings__QnADb` | Required QnA route. |
| `ConnectionStrings__PlanningDb` | Optional Planning route. Defaults to QnADb with the `planning` schema when absent or blank. |
| `DataProtection__KeyRingPath` | Persistent key directory shared with the hosts and [migration tool](migration-tool.md). Defaults to the current user's key ring. |

Native and containerized defaults use different database addresses and key directories. Keep the same runtime for seeding and serving the dataset.

## Menu

| Choice | Operation |
|---|---|
| 0 | Exit |
| 1 | Initialize essential data, add Planning and QnA samples and seed billing scenarios |
| 2 | Initialize essential data and migrate all four contexts |
| 3 | Initialize essential data and generate a large QnA performance dataset. If it already exists, confirming the prompt deletes and replaces the performance rows. |
| 4 | Clear all four contexts, then run the Planning, QnA and billing sample seed |
| 5 | Remove the performance dataset |
| 6 | Clear Tenant data, including users, memberships, billing and routes |
| 7 | Clear QnA data |
| 8 | Clear Tenant, QnA, Planning and Integrations data |
| 9 | Clear Planning data |
| 10 | Clear Integrations data |

Invalid selections exit without running a seed. Options 4 through 10 delete data. Option 3 also deletes existing performance data if you approve the replacement. Declining leaves those rows intact after essential setup. Each reset targets only its own tables. An external foreign key can prevent a reset. Cleaning one context can leave records in the other schemas without their owner or route. Use only disposable datasets.

The sample seed covers an active subscription, a trial, failed payment, cancellation, and webhook troubleshooting. Inspect background processing with the [worker guide](../architecture/querify-tenant-worker.md). For performance tests, configure row counts and command timeout through `Seed__BigData__*` before selecting option 3.
