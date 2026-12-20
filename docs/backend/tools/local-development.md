# Local development

Run these commands at the repository root with Docker Compose v2. Choose either native .NET processes or containerized .NET processes for a given database. Their network addresses and default key directories differ. The initial EF migrations target new databases.

## Infrastructure

```sh
docker compose -f devops/local/docker/compose.yml up -d
docker compose -f devops/local/docker/compose.yml ps -a
```

Wait for PostgreSQL, RabbitMQ and MinIO to be healthy and for `minio-init` to exit with status zero. The initializer ensures that the `querify-sources` bucket exists and is private.

| Service | Host addresses | Consumer |
|---|---|---|
| PostgreSQL 16 | `127.0.0.1:5432` | Tenant, Integrations, Planning and QnA |
| RabbitMQ | `127.0.0.1:5672`, management at `http://localhost:15672` | QnA upload verification and status notifications |
| MinIO | `http://localhost:5900`, console at `http://localhost:5901` | QnA source files |

Compose publishes ports on loopback. Start only `postgres` by appending its name to the first command when working exclusively with Tenant, Planning or Integrations. Local credentials match development settings. Use protected environment files for overrides. The infrastructure consumes `POSTGRES_PASSWORD`, `RABBITMQ_USERNAME`, `RABBITMQ_PASSWORD`, `MINIO_ROOT_USER` and `MINIO_ROOT_PASSWORD`. Align native application settings when overriding them.

## Native .NET

Run `dotnet --version` from the repository root. [global.json](../../../global.json) selects SDK 11.0.101 or a newer stable patch in the same feature band. All projects target `net11.0` and the persistence projects use EF Core 11 with the Npgsql 11 provider.

For a fresh database, start the [seed tool](seed-tool.md) and choose option **2**. It provisions the control plane, creates module routes and applies migrations. By default Integrations shares `qf_tenant_db` and Planning shares `qf_qna_db_01`. Each has its own schema.

```sh
dotnet run --project dotnet/Querify.Tools.Seed
```

Run the required hosts in separate terminals. The usual Portal workflow uses these three.

```sh
dotnet run --project dotnet/Querify.Tenant.Portal.Api
dotnet run --project dotnet/Querify.QnA.Portal.Api
dotnet run --project dotnet/Querify.QnA.Worker.Api
```

Use the same OS user for seed, [migration](migration-tool.md), APIs, MCP and workers, or set `DataProtection__KeyRingPath` to the same protected, persistent directory. ASP.NET Data Protection protects both module database credentials and provider connections. Losing the keys makes those values unreadable.

## Containerized .NET and Portal

The [backend Dockerfile](../../../devops/local/docker/Dockerfile) publishes with SDK 11.0.101 and runs the services and tools on ASP.NET Core 11.0.1. BuildKit gives one publish step at a time access to the NuGet cache. Each publish uses a processor count of four to limit peak memory during a multi-service build. This setting applies only during compilation. Rebuild the images after a framework upgrade. Existing databases on the current migration baseline need no reseed.

Initialize a new database with the containerized seed and choose **2**. Compose supplies the PostgreSQL service address and mounts the same `protection-keys` volume for every .NET service. Seed writes routes that resolve inside the Compose network.

Leave `ConnectionStrings__PlanningDb` unset to share the QnA database. To use a separate Planning database, supply its full connection string to Seed through the shell or a protected Compose `--env-file`. Use `Host=postgres` for the bundled server. Verify the displayed targets before selecting an action. Running Seed again can change the workspace route without moving existing data.

```sh
docker compose -f devops/local/docker/compose.yml run --rm --build seed
docker compose -f devops/local/docker/compose.yml --profile backend --profile frontend up -d --build
```

For later schema updates, run the [migration tool](migration-tool.md) once for each affected module. Apply any pending Tenant update first. QnA and Planning use the routes already stored in TenantDb. Integrations updates its schema in TenantDb. Keep the same Compose project and key volume. Both tools run on demand and depend only on PostgreSQL.

```sh
docker compose -f devops/local/docker/compose.yml run --rm --build migration --module Tenant --command database-update
docker compose -f devops/local/docker/compose.yml run --rm --build migration --module QnA --command database-update
docker compose -f devops/local/docker/compose.yml run --rm --build migration --module Planning --command database-update
docker compose -f devops/local/docker/compose.yml run --rm --build migration --module Integrations --command database-update
```

The published image supports `database-update`. Generating a migration with `migrations-add` requires the source checkout, .NET SDK and [dotnet-ef](migration-tool.md#generate-an-explicitly-requested-migration) on the host.

Provide `VITE_AUTH0_CLIENT_ID` for live login. Export variables in the shell or pass `--env-file` before the Compose subcommand. See [Portal runtime](../../frontend/tools/portal-runtime.md) for Auth0 and browser settings. The `backend` profile starts the five APIs and the QnA worker. The `frontend` profile starts Vite. To run fewer services, give their names explicitly to `up -d --build`, for example `querify.tenant.portal.api` for Planning. Compose starts required dependencies. Correct any reported startup errors and rerun the command to restart an exited service.

## Host selection

Use `dotnet run --project dotnet/<project>` natively. The corresponding Compose service name is the project name in lowercase.

| Project | Host HTTP port | Role |
|---|---|---|
| `Querify.Tenant.BackOffice.Api` | 5000 | Administrative operations |
| `Querify.Tenant.Portal.Api` | 5002 | User, tenant, billing, Planning and Integrations |
| `Querify.Tenant.Public.Api` | 5004 | Stripe webhook and Gmail push intake |
| `Querify.QnA.Portal.Api` | 5010 | QnA authoring, upload intents and SignalR |
| `Querify.QnA.Public.Api` | 5020 | Published content with `X-Client-Key` |
| `Querify.QnA.Worker.Api` | None | RabbitMQ consumer and pending upload expiry |
| `Querify.Tenant.Worker.Api` | None | Optional billing inbox and Planning reminder delivery |
| `Querify.Mcp.Server` | 5060 | Optional [MCP endpoint](../../integrations/mcp-server.md) at `/api/mcp` |

The Portal runs at `http://localhost:5500`. For Swagger sign-in, register `http://localhost:<port>/swagger/oauth2-redirect.html` for the authenticated API ports 5000, 5002 and 5010. For local HTTPS with named hosts, see [local subdomains](../../frontend/tools/local-subdomains.md).

## Optional services

- Add `--profile mcp` for the MCP server. Set `VITE_AUTH0_DOMAIN` and `VITE_MCP_URL` for Compose. For native MCP configure `ConnectionStrings__TenantDb`, `JwtAuthentication__Authority` and `JwtAuthentication__Audience` explicitly. See [MCP operator setup](../../integrations/mcp-server.md#operator-setup). Write tools require `McpServer__EnableWriteTools=true` and corresponding authorization. Follow [Gmail and OpenAI](../../integrations/gmail-openai.md) for provider setup.
- Set up Gmail in **Integrations → Gmail** per user and workspace. To [test signed delivery](../../integrations/gmail-openai.md#enable-incoming-mail), route the public HTTPS push path to Tenant Public on port 5004, preserving the path and `Authorization` header. Compose binds to loopback. Supply a reachable HTTPS gateway or tunnel for external delivery.
- Add `--profile tenant-worker` for the [Tenant worker](../architecture/querify-tenant-worker.md). Its Compose configuration enables billing intake processing by default. Configure `TenantPublic__Billing__Stripe__WebhookSecret` on Tenant Public API for webhook verification.
- For local Querify system notifications, enable `PLANNING_EMAIL_REMINDERS_ENABLED=true` and add both `--profile tenant-worker` and `--profile smtp`. Set `BILLING_WEBHOOK_INBOX_ENABLED=false` for reminders alone. SMTP4Dev accepts mail on port 1025 and shows it at `http://localhost:4590`. Schedule an email reminder with a test account and check that the recipient is that account's Querify address. The local sink can display notifications for every workspace, so use synthetic data. Personal Gmail messages use the Gmail API independently.
- Set `OTEL_EXPORTER_OTLP_ENDPOINT` for QnA Portal and worker telemetry only when a collector is available.
- Local upload verification uses `SourceUpload__ThreatScanningMode=Noop` in Development. Production requires `ClamAV` and access to the clamd Unix socket through `SourceUpload__ClamAvSocketPath`.

## Shutdown

Stop native processes in their terminals. Shut down the optional subdomain proxy separately. Stop every Compose profile while preserving data and keys with this command.

```sh
docker compose -f devops/local/docker/compose.yml --profile "*" down
```

Adding `-v` also destroys the project's PostgreSQL, RabbitMQ, MinIO and key volumes. Reserve that option for disposable local data.
