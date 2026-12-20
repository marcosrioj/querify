# Querify

Querify brings workspace knowledge and personal planning into one Portal. Users select a workspace through an active membership. Each module uses the same tenant ID.

| Module | Responsibility |
|---|---|
| Tenant | Identity, memberships, permissions, billing and database routing |
| QnA | Shared spaces, questions, answers, sources, tags, search, feedback and votes |
| Planning | Personal lists, tasks, subtasks, calendars, events and activity, scoped by user and tenant |
| Integrations | Optional Gmail, OpenAI and email classification, scoped by user and tenant |

Planning stores its data locally in PostgreSQL. It works without a Google connection. Users can connect Gmail and OpenAI to classify incoming messages and create Planning tasks or events. The [MCP server](docs/integrations/mcp-server.md) uses the same application services over OAuth-protected HTTP.

## Run locally with Docker Compose

Use Docker Compose v2 from the repository root. For authenticated Portal access, set the Auth0 SPA client ID in `VITE_AUTH0_CLIENT_ID` and configure the matching authority, audience and callback URLs as described in [Portal runtime](docs/frontend/tools/portal-runtime.md).

1. Start PostgreSQL, RabbitMQ and MinIO.

   ```bash
   docker compose -f devops/local/docker/compose.yml up -d
   ```

2. Initialize a fresh local database. Choose **2** in Seed to set up tenant metadata and module schemas. Use **1** for QnA, Planning and billing samples. Integrations starts without credentials. See the [Seed menu](docs/backend/tools/seed-tool.md) and the [Migration commands](docs/backend/tools/migration-tool.md) for each context.

   ```bash
   docker compose -f devops/local/docker/compose.yml run --rm --build seed
   ```

3. Start the APIs, QnA worker and Portal. Open [localhost:5500](http://localhost:5500).

   ```bash
   docker compose -f devops/local/docker/compose.yml --profile backend --profile frontend up -d --build
   ```

The current EF migrations establish fresh baselines. They provide no upgrade path for earlier schemas. In Compose, Seed stores container-resolvable routes using `Host=postgres`. The shared `protection-keys` volume supplies the data protection keys used by these services. Preserve this volume with the databases.

Optional profiles include `--profile mcp`, `--profile tenant-worker` and `--profile smtp`. See [worker configuration](docs/backend/architecture/querify-tenant-worker.md) to enable billing or email reminders. Stop all profiles while retaining volumes with the following command.

```bash
docker compose -f devops/local/docker/compose.yml --profile '*' down
```

## Run the application from source

Install the [.NET SDK selected by global.json](global.json) (11.0.101 or a later stable patch in the 11.0.1xx band), Node.js and npm. The SDK includes the .NET 11 and ASP.NET Core 11 runtimes. Start the base services with step 1 above. Run Seed and the APIs from the same host environment so that database routes and protection keys match. Configure `DataProtection__KeyRingPath` consistently for processes that share a database.

```bash
dotnet restore Querify.sln
dotnet build Querify.sln --no-restore
dotnet run --project dotnet/Querify.Tools.Seed
```

Choose **2** in Seed. Start each needed host separately with `dotnet run --project dotnet/<project>`. Use the [local development guide](docs/backend/tools/local-development.md) for infrastructure endpoints and configuration. The optional [subdomain proxy](docs/frontend/tools/local-subdomains.md) supports local HTTPS.

| Project | Responsibility | Local port |
|---|---|---|
| `Querify.Tenant.BackOffice.Api` | Global tenant and user administration | 5000 |
| `Querify.Tenant.Portal.Api` | Workspace, profile, billing, Planning and Integrations | 5002 |
| `Querify.Tenant.Public.Api` | Stripe webhooks and Gmail push notifications | 5004 |
| `Querify.QnA.Portal.Api` | Workspace QnA and SignalR notifications | 5010 |
| `Querify.QnA.Public.Api` | Public QnA, votes and feedback | 5020 |
| `Querify.QnA.Worker.Api` | Upload verification and expiry | No HTTP listener |
| `Querify.Tenant.Worker.Api` | Stripe inbox and Planning email reminders | No HTTP listener |
| `Querify.Mcp.Server` | Optional MCP server | 5060 |

Configure the Portal using `apps/portal/.env.example` as a template for `.env`.

```bash
cd apps/portal
npm ci
npm run dev
```

## Access and verification

- Both Portal APIs validate Auth0 bearer tokens and require one `X-Tenant-Id` by default. They check active membership on every workspace request. Invalid headers return 400. Unavailable workspaces return the same 403.
- Profile, workspace discovery, creation and `/version` use account access without a workspace header. Use `POST /api/tenant/tenants/create` to become the owner of a new workspace or `POST /api/tenant/tenants/update` as the selected workspace's owner. Both accept only `name` and `edition`. See the [access table](docs/backend/architecture/dotnet-backend-overview.md).
- Verify [token lifetimes and browser policy](docs/frontend/tools/portal-runtime.md#production-token-and-browser-checks) before deploying the Portal.
- Public QnA requests use `X-Client-Key`. Tenant Public verifies Stripe signatures and Google Pub/Sub identity tokens.
- Error reporting is opt-in. Only production API hosts with an external `Sentry__Dsn` register Sentry. Reports keep exception types and code locations. Request content, user context, breadcrumbs, traces and profiling are disabled.
- Trace export requires `OpenTelemetry__Otlp__Endpoint` or the Compose override `OTEL_EXPORTER_OTLP_ENDPOINT`. New traces use 10% sampling.
- Each user sets up [Gmail](docs/integrations/gmail-openai.md#connect-gmail) in **Integrations → Gmail** for the selected workspace. The Portal generates a unique push URL for that user and workspace. See the [step-by-step guide in Brazilian Portuguese](docs/business/gmail.md).
- See the [documentation index](docs/README.md), [execution guide](docs/execution-guide.md), [backend tests](docs/backend/testing/integration-testing-strategy.md) and [Portal validation](docs/frontend/testing/validation-guide.md) before contributing.
- Follow [AGENTS.md](AGENTS.md) when making changes. Run `node devops/local/verify-docs.mjs` to check local documentation links, index coverage and shared enum values. Compare changed behavior with its guides and tests as well.
