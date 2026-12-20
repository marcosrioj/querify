# Querify solution architecture

The Portal, HTTP clients and [MCP clients](../../integrations/mcp-server.md) use one workspace identity across the product. Runtime boundaries follow who owns the operation, which identity authorizes it and which records it can change.

## Solution shape

| Path | Responsibility |
|---|---|
| `Querify.sln` and `dotnet/` | .NET hosts, feature projects, contracts, persistence, tests and tools |
| `apps/portal/` | Authenticated workspace UI |
| `devops/local/docker/` | [Local infrastructure and runtime profiles](../tools/local-development.md) |
| `devops/local/simulatedev/` | Optional [local subdomains](../../frontend/tools/local-subdomains.md) |
| `docs/` | Architecture, operational guides and [workflows](../../execution-guide.md) |

Follow the [solution and namespace layout](repository-rules.md#solution-and-namespace-layout) when adding or moving a project. The architecture tests check the hierarchy in `Querify.sln` against the files under `dotnet/`.

## Module boundaries

| Owner | Stored state | Runtime |
|---|---|---|
| Tenant and User | `TenantDbContext` owns users, workspaces, memberships, module routes, public client keys, billing, entitlements, inbox and outbox. | Tenant Portal, BackOffice and Public APIs. The optional Tenant worker processes queues. |
| QnA | `QnADbContext` owns workspace knowledge, sources, generation runs, links, workflow, signals and activity. Object storage holds files. | QnA Portal and Public APIs. The QnA worker verifies uploads and expires abandoned intents. |
| Planning | `PlanningDbContext` owns personal task lists, occurrences, calendars and activity. | Tenant Portal API and the shared MCP adapter. |
| Integrations | `IntegrationsDbContext` owns user and workspace credentials, provider registrations, subscriptions and triage settings. | Tenant Portal API manages personal OAuth settings. Tenant Public API receives Gmail pushes. MCP reuses the authorized provider services. |

Tenant and User share a control plane. The same user can hold different membership roles in different workspaces. Product data uses the authenticated workspace ID. Planning and Integrations also require the authenticated user ID. A module selects the store and business rules for an operation. It does not create another workspace identity.

The local installation needs one PostgreSQL instance. Integrations uses its own schema in TenantDb. Planning defaults to its own schema in the QnA database and can use a separate database. Each context owns its migration history. Database location and access checks are independent. See the [backend overview](dotnet-backend-overview.md) for resolution and filtering.

## Application boundaries

Hosts compose dependencies, authentication, middleware, endpoints and feature registration. Business projects use the smallest relevant `Querify.<Module>.<Surface>.Business.<Feature>` boundary. Examples include QnA Question, Planning Calendar, Integrations Mail and Tenant Billing. DTO contracts live in the corresponding `Querify.Models.*` project. Shared infrastructure handles session access, EF conventions, transport, storage, telemetry and API errors.

| Entry point | Dispatch |
|---|---|
| HTTP controller | Service → command or query |
| Broker consumer | Consumer service → command or query |
| Hosted service | Processor service → command or query |
| Event | Notification service → command or query |
| MCP tool | Authorized invocation → existing feature service or handler |

Controllers handle transport mapping. Services own feature telemetry and dispatch. MediatR handlers orchestrate validation, persistence and event publication. Pure entity rules belong to the owning domain. See [QnA domain ownership](qna-domain-boundary.md) and [CQRS contracts](solution-cqrs-write-rules.md).

Use the shared `ApiErrorException` for user-correctable request failures. `ApiErrorHandlingMiddleware` writes `{ ErrorCode, MessageError, Data }` with PascalCase keys. `Data` is null or a string containing serialized JSON. Keep messages stable and update Portal localization when changing them.

## Persistence and isolation

- Register workspace databases using `AddWorkspaceDatabase<TContext>(module)`. The session supplies the selected tenant. The module selects its database route.
- Keep workspace and private-record filters in persistence. Validate tenant-owned references before save, including links and parent chains. Reject missing or cross-owner references. Limit filter bypasses to explicit administrative, integrity or background operations with their own ownership checks.
- In contexts using `BaseDbContext<TContext>`, place pre-save invariants in `OnBeforeSaveChangesRules()`. The base context applies soft delete, audit fields and UTC normalization. Capture history in `OnBeforeSaveChanges()` after those changes.
- Store instants in UTC. Keep intentional calendar dates and zone identifiers distinct from instants. Preserve the user's scheduling zone for recurring events.
- Protect database routes and provider credentials with the shared Data Protection key ring. Keep key storage restricted, durable and separate from database backups.

## Work that crosses processes

A completed source upload triggers RabbitMQ verification. The consumer opens a tenant scope, verifies the expected object and publishes status. The Portal delivers updates through an authenticated SignalR session. A Stripe webhook is verified at Tenant Public ingress and persisted before processing. Planning queues requested email reminders for delivery by the Tenant worker. Gmail classification uses authenticated provider pushes. The [workers guide](querify-tenant-worker.md) covers ownership, leases, retries and delivery limitations.

See [repository rules](repository-rules.md) for implementation constraints and [integration testing](../testing/integration-testing-strategy.md) for verification. Exercise successful flows and rejected access across users and tenants whenever changing routing or ownership.
