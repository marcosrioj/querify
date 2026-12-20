# Integration Testing Strategy

## Purpose

This document explains what integration testing means in Querify, which parts of the solution are already covered, and where the current test investment should grow next.

## Guiding principle

Querify integration tests should validate real behavior across component boundaries with production-like rules, not mocked approximations of the stack.

That means preferring:

- real PostgreSQL
- real EF Core migrations
- realistic tenant and session context
- realistic middleware and handler execution

## Current automated test landscape

The repository currently contains these backend-facing automated test projects:

- `Querify.QnA.Portal.Test.IntegrationTests`
- `Querify.QnA.Public.Test.IntegrationTests`
- `Querify.QnA.Worker.Test.IntegrationTests`
- `Querify.Mcp.Test.IntegrationTests`
- `Querify.Tenant.BackOffice.Test.IntegrationTests`
- `Querify.Tenant.Portal.Test.IntegrationTests`
- `Querify.Planning.Portal.Test.IntegrationTests`
- `Querify.Integrations.Portal.Test.IntegrationTests`
- `Querify.Tenant.Public.Test.IntegrationTests`
- `Querify.Tenant.Worker.Test.IntegrationTests`
- `Querify.Common.Architecture.Test.IntegrationTests`

The service test projects focus on command/query behavior, EF relationships, tenant integrity, and negative paths. The architecture test project enforces repository rules such as the write-side contract expectations from [`../architecture/repository-rules.md`](../architecture/repository-rules.md).

### Controller and query contract coverage

`WriteEndpoints_MustDeclareSimpleResponseTypes` scans C# controller source in scoped projects for `[HttpPost]`, `[HttpPut]` and `[HttpPatch]`. It checks success metadata written with `typeof(T)` or `ProducesResponseType<T>`, including actions returning `Task<JsonResult>` and simple typed tasks. It flags unrecognized action signatures. The two special responses are the upload intent DTO and Stripe's empty 200. This check cannot verify runtime bodies, status selection, or generated OpenAPI. Exercise those through the HTTP pipeline when changing a contract.

QnA Public `QuestionQueryTests` covers publication independent of space visibility, global counts, public history redaction and citation eligibility. Keep internal answers, draft activity and nonverified uploads in the fixtures so accidental exposure fails the tests.

### Workspace access coverage

- `TenantPortalHttpTests.TextEdits.cs` sends authenticated description and QnA text patches through both Portal hosts. It covers exact whitespace, owner and workspace isolation, stale revisions and original strings, field restrictions and undo. `QuestionTextEditTests` checks the activity change set, accepted answer, follow-ups and length limits. `TaskCommandQueryTests` and `EventReminderQueueTests` verify that editing a description preserves scheduling and reminder behavior.
- `RepositoryArchitectureComplianceTests.TenantHeader_OnlyAccessMiddlewareMayReadTheWorkspaceHeader` scans for calls to `GetTenantIdFromHeader` and `TryGetTenantIdFromHeader`, header indexers, `TryGetValue`, `ContainsKey` and named `FromHeader` binding using the literal or `TenantHeaderName`. `TenantResolutionMiddleware` and `McpHttpAccess` are the allowed callers. Negative samples include extra reads inside the shared parser. This source check cannot follow arbitrary aliases or dynamically constructed header names.
- In the Integrations suite, `PortalArchitectureTests.PortalEndpoints_MustMatchReviewedScopesAndRequestContracts` boots both Portal hosts in Development and Production. It checks `EndpointDataSource` against `ReviewedRoutes` and inspects action parameters and nested request DTOs. It also verifies that `/openapi/v1.json` serves OpenAPI 3.1 in Development and returns 404 in Production. The `RouteGuard_` and `RequestGuard_` tests exercise unreviewed routes, scope changes and caller-selected tenant IDs.
- `TenantPortalHttpTests` exercises workspace administration and billing through the real HTTP pipeline with synthetic JWTs and SQLite. It covers owner and member permissions, revocation, stale inputs, account endpoints and Swagger headers. `UnavailableWorkspacesReturnIdenticalForbiddenResponses` and the Tenant Portal suite's `TenantPortalAccessTests` require identical 403 responses for missing, inactive, deleted and non-member cases.
- The QnA Portal suite uses `TenantReferenceTests` to compare foreign and missing references. `PlanningOwnershipTests` verifies 404 parity for private records and the generic 403 for invalid tracked owners.
- `McpOAuthTests` verifies selection by header or canonical workspace URL, owner-only key and billing access, workspace argument rejection, transport limits and revocation during tool execution. `McpOAuthTests.OfficialClient.cs` drives the C# SDK through discovery, PKCE and a QnA call against the test host. A simulated issuer verifies the full resource and base audience. Another case rejects their difference. `McpOAuthTests.PublicClient.cs` reuses a single public client and base resource with a workspace header. It creates a workspace, invites a second user and revokes access through Portal handlers. The suite rejects an incorrect issuer and client credentials in place of a user token. The public flow advertises `none` first and rejects client authentication during the PKCE exchange. A separate test lists Basic first and verifies how a strict issuer rejects the empty-password request from SDK 2.4.1. Follow the [MCP staging check](../../integrations/mcp-server.md#verify-access) for the deployed issuer.

## What counts as an integration test here

An integration test should verify at least two real components working together, for example:

- handler plus EF Core plus PostgreSQL
- handler plus the real EF Core model on an isolated relational SQLite database for deterministic PR coverage
- middleware plus auth/session context plus persistence
- controller plus tenant resolution plus database state
- event publication plus consumer execution
- worker processor plus retry and lease state plus persistence

What it is not:

- a pure unit test with mocked repositories
- a browser-level end-to-end test
- a DTO-only contract test without runtime behavior

## Current strengths

The current test suite is strongest on:

- command and query correctness
- tenant-aware persistence rules
- `DbContext` tenant-integrity rules for tenant-owned relationships
- soft-delete and filter behavior
- background worker and platform-flow integration coverage
- repository rule-compliance checks for command and write conventions

## Current weaker areas

The weaker areas are still:

- full API auth and authorization coverage
- queue callback end-to-end verification back into the caller services
- observability assertions
- resilience and fault-injection scenarios

## Highest-risk areas

| Area | Why it matters |
|---|---|
| tenant isolation | a regression here becomes a cross-tenant data leak |
| auth and claim mapping | protected APIs can silently fail open or fail closed |
| migrations | schema drift blocks releases and breaks runtime startup |
| public client-key resolution | public QnA traffic depends on correct tenant resolution |
| background processing flows | retries, leases, or duplicate handling can change system behavior |

## Execution tiers

### PR and CI tier

Use this tier for fast, deterministic checks that should block merges.

Focus:

- real database-backed tests
- command and query correctness
- tenant isolation
- critical auth and negative-path coverage
- architecture compliance tests

### Nightly tier

Use this tier for heavier cases that are useful but too expensive for every PR.

Focus:

- concurrency and race conditions
- migration drift
- retry and idempotency behavior
- RabbitMQ, and other container-backed collaboration points

### Pre-release tier

Use this tier to validate production readiness.

Focus:

- the full integration pack
- provider sandbox checks where applicable
- backward compatibility and observability validation

## Environment strategy

- use isolated databases per run when possible
- use the shared in-memory SQLite harness for fast handler, projection, relationship, and tenant-integrity coverage that does not depend on PostgreSQL-specific behavior
- use isolated PostgreSQL databases for migrations, provider-specific SQL, collation, concurrency, and release-critical persistence behavior
- keep test data deterministic
- avoid sharing mutable global state between tests
- prefer builders and factory helpers over ad hoc entity setup
- never depend on test execution order

## Data strategy

- use synthetic data only
- keep time-sensitive tests deterministic by controlling timestamps explicitly
- seed only the minimum scenario data needed for the test

## Test commands

Run `devops/local/verify-databases.sh` on a Unix host with Bash, the [.NET 11 SDK](../tools/local-development.md#native-net) and local PostgreSQL server tools. Run as a regular user. Set `PG_BINDIR` to the directory containing `initdb`, `pg_ctl` and `psql` if `pg_config` is unavailable. The test creates a temporary cluster on a private Unix socket and removes it on exit. It exercises the Seed menu and the Migration CLI with shared and separate Planning storage, repeated updates, ownership checks and isolated cleanup. It discards inherited application connection settings.

Run `dotnet test Querify.sln` for the complete suite. The Planning tests default to isolated SQLite. To repeat the Planning database scenarios against PostgreSQL, point `QUERIFY_PLANNING_TEST_DB` at a disposable database with the Planning migrations already applied. Each run creates personal records under unique tenant and user IDs. Do not point the tests at a shared database.

After changing a database provider, repeat the SQLite suite in a non-UTC process, for example `env -u QUERIFY_PLANNING_TEST_DB TZ=America/Vancouver dotnet test dotnet/Querify.Planning.Portal.Test.IntegrationTests`. Calendar and task projections must return UTC timestamps even when SQLite reads the stored values without a time zone.

The Integrations tests exercise Tenant Portal with signed synthetic JWTs and Tenant Public with signed Pub/Sub deliveries. They cover access revocation, Google client isolation by user and workspace, tenant and profile routing, notification signatures, deduplication and mail classification with local provider responses. The MCP suite uses its own synthetic issuer. Neither suite needs live provider credentials.

Run the current service integration suites individually.

```bash
dotnet test dotnet/Querify.Planning.Portal.Test.IntegrationTests
dotnet test dotnet/Querify.Integrations.Portal.Test.IntegrationTests
dotnet test dotnet/Querify.Mcp.Test.IntegrationTests
dotnet test dotnet/Querify.QnA.Worker.Test.IntegrationTests
dotnet test dotnet/Querify.QnA.Portal.Test.IntegrationTests/Querify.QnA.Portal.Test.IntegrationTests.csproj
dotnet test dotnet/Querify.QnA.Public.Test.IntegrationTests/Querify.QnA.Public.Test.IntegrationTests.csproj
dotnet test dotnet/Querify.Tenant.BackOffice.Test.IntegrationTests/Querify.Tenant.BackOffice.Test.IntegrationTests.csproj
dotnet test dotnet/Querify.Tenant.Portal.Test.IntegrationTests/Querify.Tenant.Portal.Test.IntegrationTests.csproj
dotnet test dotnet/Querify.Tenant.Public.Test.IntegrationTests/Querify.Tenant.Public.Test.IntegrationTests.csproj
dotnet test dotnet/Querify.Tenant.Worker.Test.IntegrationTests/Querify.Tenant.Worker.Test.IntegrationTests.csproj
```

Run the architecture rules suite:

```bash
dotnet test dotnet/Querify.Common.Architecture.Test.IntegrationTests/Querify.Common.Architecture.Test.IntegrationTests.csproj
```

## Current priorities

### Must stay strong

- tenant-aware DB behavior
- CRUD and business-rule flows in Tenant and implemented module domains
- migration application from a clean database
- architecture compliance around command and write contracts

### Should be expanded next

- API-level auth coverage across protected endpoints
- queue-driven platform worker scenarios
- Active membership checks and immediate revocation
- failure-path testing for provider or infrastructure outages

## Practical rules for new tests

- use real infrastructure unless the dependency is intentionally outside the test boundary
- keep assertions tied to business behavior, not only implementation details
- cover both happy paths and security or tenancy negative paths
- when an `IMustHaveTenant` relationship is added or changed, cover the owning `DbContext/TenantIntegrity` rule with same-tenant success and cross-tenant failure cases
- assert missing referenced tenant-owned records when that failure mode is possible
- when a production dependency becomes mandatory, update the tests instead of weakening production code
- add architecture-rule assertions when the repository introduces new cross-cutting standards

## Related documents

- [`../architecture/dotnet-backend-overview.md`](../architecture/dotnet-backend-overview.md)
- [`../architecture/solution-cqrs-write-rules.md`](../architecture/solution-cqrs-write-rules.md)
- [`../architecture/repository-rules.md`](../architecture/repository-rules.md)
