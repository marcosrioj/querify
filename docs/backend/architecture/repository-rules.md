# Repository Rules

## Objective

Use existing Querify architecture standards. Do not introduce parallel patterns.
When Commands or Queries become large, slice them into small, cohesive parts so behavior stays maintainable, testable, and reusable under SOLID + DDD.

## Authoritative Sources

1. [`solution-cqrs-write-rules.md`](solution-cqrs-write-rules.md)
2. [`../../../README.md`](../../../README.md)
3. [`../testing/integration-testing-strategy.md`](../testing/integration-testing-strategy.md)

If this file conflicts with those sources, those sources win.

## Scope

Apply these rules to:

- `Querify.QnA.*`
- `Querify.Planning.*`
- `Querify.Integrations.*`
- `Querify.Tenant.*`
- `Querify.Common.*`
- `Querify.Models.Common`
- `Querify.Models.QnA`
- `Querify.Models.Planning`
- `Querify.Models.Integrations`
- `Querify.Models.Tenant`
- `Querify.Models.User`
- `Querify.Tools.*`

## Non-Negotiable Architecture Rules

### Solution and namespace layout

These naming rules cover every project in `Querify.sln`, including MCP, tools and tests.

- Place each project under a solution folder. A folder can hold several projects or several subfolders. Only leaf folders can contain projects.
- Start with `Querify`, append the solution folder names in order and use at most one additional segment for the project. Preserve case throughout. For example, `Planning/Common/Domain` holds `Querify.Planning.Common.Domain` and `Planning/Portal/Business` holds `Querify.Planning.Portal.Business.Calendar`.
- Place integration test projects directly in the owning module or service’s `Test` folder. Every project in a `Test` folder must end in `.Test.IntegrationTests`.
- Use the same name for the solution project, directory under `dotnet/`, project filename before `.csproj`, assembly and root namespace. An explicit package ID must match as well.
- Declare one namespace per C# source file. Append its subdirectories to the root namespace in order. For example, `Querify.Mcp.Test.IntegrationTests/Security/McpOAuthTests.cs` declares `Querify.Mcp.Test.IntegrationTests.Security`.

### 1. CQRS write contract

- Command handlers default to `Guid`, `bool`, `string` or `void`.
- Reserve complex responses for query handlers, subject to the upload-intent exception below.
- Keep DTOs, lists, paged results and wrapper response objects out of other commands.
- The only current exception is QnA Source `upload-intent`, which returns the short-lived
  presigned upload credential required for the immediate direct browser PUT.
- Other command handlers must never implement `IRequestHandler<TCommand, TComplex>` where `TComplex` is a DTO, list, paged result, or wrapper object.
- No read-after-write inside command flow.
- Query DTOs are read-side only (`GET` plus query handlers).

### 2. Write path behavior

- `POST`, `PUT` and `PATCH` endpoints normally return simple write outcomes. The Stripe webhook acknowledges new and duplicate events with an empty 200.
- The QnA Source `upload-intent` endpoint is the only complex write response because it returns
  the short-lived presigned upload credential tied to the newly-created pending source.
- Services and controllers stay orchestration-thin.
- Default to a correlation `Guid` and `202 Accepted` for new asynchronous requests. Preserve the [existing HTTP contracts](solution-cqrs-write-rules.md#existing-http-contracts).

### 3. Read path performance

- Treat `GET` endpoints and query handlers as hot paths. Assume they may be called by millions of users.
- Query handlers must default to `AsNoTracking()` and project directly to the response DTO before materialization.
- Do not materialize EF entities only to call a mapper when the same shape can be expressed with `Select(...)`.
- Avoid `Include(...)` in query handlers. Use DTO projection, filtered child subqueries, or separate explicit queries for optional collections.
- Apply filters and sorting on `IQueryable` before `CountAsync`, `Skip`, and `Take`; page parent rows before loading expensive child details.
- Public detail reads must honor their include flags. The [question list](dotnet-backend-overview.md#question-reads) always returns summaries. Exclude private history fields and storage metadata from public projections.
- Prefer `FirstOrDefaultAsync` on primary keys, unique slugs and other constrained keys. The BackOffice `GetTenantConnection` query deliberately uses `SingleOrDefaultAsync` on the primary key to assert uniqueness.
- When adding a query filter, search field, sort field, or high-cardinality relationship lookup, add or update the matching EF index and migration in the owning persistence project.
- Keep returned columns limited to the DTO contract; never return internal fields because they are easy to load.

### 4. Handler quality

- `Handle(...)` remains short, explicit, and orchestration-focused.
- Split large logic into focused methods or classes without changing behavior.
- Preserve transaction boundaries and side-effect order during refactoring.

### 5. Test contract discipline

- Tests must adapt to production contracts; do not weaken production design for tests.
- If dependencies change, update unit test doubles and integration fixtures.
- Keep integration-first behavior with real DB and real migrations where defined.

### 6. Querify module physical boundary

- Tenant, QnA, Planning and Integrations are the current Querify modules. Every module must keep the established feature-scoped physical decomposition style used by the solution.
- Each entity or surface concern gets its own business project inside the owning module, for example `Querify.QnA.Portal.Business.Question` or `Querify.QnA.Public.Business.Vote`.
- Do not introduce monolithic aggregation projects such as `Querify.<Module>.Portal.Business` or `Querify.<Module>.Public.Business`.
- Keep source files physically inside the owning module feature project directory.
- Do not use linked source items such as `<Compile Include="..\\..." Link="...">` for module business feature projects.
- API hosts compose module features through feature-level `Add*Business()` registrations.
- Integration tests reference the owning feature projects directly and follow feature folders such as `Tests/Question/QuestionCommandQueryTests.cs`.
- Command handlers and query handlers own the use-case logic directly, matching the solution's physical project pattern.
- Do not introduce generic module helper files such as `*Operations.cs`, `PagedQuery.cs`, `<Module>ProjectionMapper.cs`, `<Module>ActivityMetadata.cs`, or `SignalRequestContext.cs`.
- The allowed helper exception is a feature-specific request-context helper such as `FeedbackRequestContext.cs` or `VoteRequestContext.cs`.
- Keep product entities anemic. Preserve the [shared Tenant operations](#shared-control-plane-operations) in their current control-plane boundary.
- Do not add command-like methods, factory methods, behavior methods, or convenience projection properties to module persistence entities.
- Keep state transitions, relation management, validation, and projection shaping inside commands, queries, and feature-local private methods.
- Behavior must live in its owning feature and persistence projects.

### 7. Module model contract boundary

- Module contract projects such as `Querify.Models.QnA`, `Querify.Models.Planning`, `Querify.Models.Integrations`, and `Querify.Models.Tenant` must keep the same feature-folder DTO layout used across the solution.
- Keep DTOs in real feature folders such as `Dtos/Question/QuestionDto.cs` or `Dtos/Answer/AnswerCreateRequestDto.cs`.
- Do not keep aggregate files such as `Dtos/QuestionDtos.cs` or any other `*Dtos.cs` catch-all file in module contract projects.
- Keep namespaces and file ownership coherent with the folder that owns the DTO.
- Do not introduce pseudo-entity folders such as `Dtos/Link`; link DTOs belong to the owning feature folders like `Dtos/Answer`, `Dtos/Question`, or `Dtos/Space`.
- Write-side `*RequestDto` types must be flat and must not inherit from other request DTO types.
- Query request DTOs for paged or sorted list reads may inherit the shared pagination base used by the project pattern.
- Each write-side request DTO must declare its own properties explicitly.

### 8. Module DbContext and tenant integrity defaults

- Both Portal hosts apply `WorkspaceRequired` by default. Reserve `[AccountScoped]` for authenticated operations independent of a workspace. Register each route and its scope in `PortalArchitectureTests.ReviewedRoutes`. See [workspace access coverage](../testing/integration-testing-strategy.md#workspace-access-coverage).
- Resolve the user and workspace once at the entry point. Only `TenantResolutionMiddleware` and `McpHttpAccess` may read `X-Tenant-Id`. Use `ISessionService.GetTenantId()` inside a workspace scope. Select the product route through `AddWorkspaceDatabase<TContext>(module)`.
- Portal actions must not accept a `tenantId` parameter or a request DTO with a `TenantId` property. A credential copy uses `SourceTenantId` for the second workspace. Verify active membership in both workspaces for the same user.
- Keep the workspace ID consistent across QnA, Planning, Integrations and the control plane. Private records also require the user ID.
- Public QnA uses the tenant resolved from `X-Client-Key`. Keep tenant filtering active for public reads and signals.
- Module `DbContext` classes live under `DbContext/<Module>DbContext.cs`.
- Save-time persistence concerns live under focused `DbContext/<Concern>` folders.
- Reserve `Extensions` for registration and composition, with the existing `ControlPlaneQueue` exception below.
- These rules are the default pattern for tenant module persistence.
- Module invariants and tenant-integrity checks that must run before audit/history belong in `OnBeforeSaveChangesRules()`.
- Auto-history capture belongs in `OnBeforeSaveChanges()` so it runs after soft-delete and audit rules.
- Tenant integrity is enforced by the owning module `DbContext`, not repeated in every command handler.
- When an `IMustHaveTenant` entity references another tenant-owned record, add or update a focused extension under `DbContext/TenantIntegrity/<Entity>TenantIntegrityExtension.cs`.
- Use one tenant-integrity extension per checked entity or relationship.
- Enforce the rule “cross-tenant references fail exactly like missing references; error messages never contain tenant IDs”. Match both the 404 status and the missing-reference message.
- When resolving a referenced tenant ID, use `TenantIntegrityGuard` with `TenantIntegrityLookupCacheBase` or the module's lookup cache. Use `IgnoreQueryFilters()` for that lookup and pass the referenced entity name and record ID to the guard.
- Planning activity links to tasks and events must match the workspace, user and record kind. Check pending records explicitly. For persisted history, disable only `SoftDelete` and retain the `Workspace` and `Owner` filters. A mismatch on a tracked row's own identity is an internal invariant and returns a generic 403.
- Do not add empty tenant-integrity extensions for entities with no tenant-owned relationships; record that no rule is needed in the change notes or tests instead.

### 9. UTC date and time contract

- Persisted backend timestamps must represent UTC instants.
- Use `DateTime.UtcNow` or provider UTC values such as Unix epoch conversion with `.UtcDateTime` for generated timestamps.
- Do not use `DateTime.Now`, `DateTime.Today`, `DateTimeOffset.Now`, or `.ToLocalTime()` in backend code. The architecture compliance suite enforces this.
- Name new persisted and DTO timestamp properties with a `Utc` suffix when they are not inherited from `BaseEntity`/`AuditableEntity`; existing provider/internal fields without the suffix must still store UTC values.
- `BaseDbContext<TContext>` normalizes tracked `DateTime` and nullable `DateTime` values to UTC before save. `Local` values are converted, and unspecified values are treated as already-UTC.
- Backend APIs return UTC timestamps. User-facing timezone conversion belongs at the presentation edge, such as the Portal date rendering helpers.

## Folder Ownership Rules

| Location | Allowed | Not allowed |
|---|---|---|
| `Commands/<Action>` | write request plus handler orchestration, including worker batch workflow behavior | read DTO shaping, query concerns |
| `Queries/<Action>` | read handlers and DTO projection, with the [Planning recurrence exception](dotnet-backend-overview.md#planning-and-integrations) | other write mutations |
| `Controllers` | HTTP mapping such as status code, routing, request and response transport | business rules, data access logic, feature telemetry spans |
| `Service` | thin application coordination, MediatR dispatch, and feature telemetry spans | HTTP concerns, DTO projection for reads after write, EF workflow, broker behavior, storage behavior, domain decisions |
| `Abstractions` | interfaces and contracts only | implementations or behavior |
| `Extensions` | DI and composition wiring, existing Tenant `ControlPlaneQueue` | new business logic |
| `DbContext` | context classes and save-time persistence concerns such as tenant integrity, audit, soft delete, and auto history | command/query orchestration or feature business workflow |
| `DbContext/TenantIntegrity` | one focused tenant relationship guard per entity or relationship | generic helpers unrelated to tenant-owned relationships |
| `Dtos`, `Enums`, `Models` | data shape and types only | domain or orchestration behavior |
| `Helpers` | pure helpers, approved feature request contexts and existing `TenantUserHelper` | new use-case workflows or feature business rules |

### Shared control-plane operations

`Querify.Common.EntityFramework.Tenant` shares three operations across entry points. `Tenant.RotateClientKey()` replaces the tenant key. `Extensions/ControlPlaneQueue` owns queue claims, leases and finalization. `Helpers/TenantUserHelper` resolves members, adds and removes memberships, applies ownership changes and persists membership updates. Preserve these responsibilities when maintaining existing callers. Keep new feature behavior in its owning action or reusable domain rules.

Hard rule: do not place new behavior in folders that already exist for a different concern.

## Universal Command and Query Slicing Rules

1. One action, one intent boundary.
   - A command or query represents one use case.
   - Do not mix unrelated goals in one action, for example create plus report plus export.

2. Handler is orchestration, not business engine.
   - `Handle(...)` coordinates phases and delegates behavior.
   - Keep behavior in the owning action boundary and feature-local collaborators.
   - Do not move use-case behavior into controllers, generic helpers, transport services, or persistence entities.
   - Use exactly these entrypoint boundaries:
     `Controller -> Service -> Command/Query`,
     `Consumer -> ConsumerService -> Command/Query`,
     `HostedService -> ProcessorService -> Command/Query`,
     or `Event -> NotificationService -> Command/Query`.
   - Do not start feature telemetry spans first in controllers, consumers, hosted services,
     command handlers, or query handlers unless the implementation prompt explicitly asks
     for that exception.
   - Consumers, hosted services and events are adapter-only
     entrypoints. They call the named service layer and do not own command/query behavior.
   - Consumers resolve/call a `ConsumerService`.
   - Hosted services are schedulers only. They resolve/call a `ProcessorService`.
   - `ProcessorService` classes coordinate only: open telemetry, set tags, and dispatch one
     MediatR command/query. They do not query EF, publish to brokers, call storage, implement
     retry/finalization rules, or make domain decisions.
   - Commands/queries own worker workflow behavior after the processor service dispatches them.
   - Pure domain decisions belong under the owning common-domain `BusinessRules/<Feature>`
     folder, not in API or worker `Services`.

3. Slice by explicit phases.
   - Use this order as default: validate -> authorize -> load -> apply domain behavior -> persist -> publish or integrate.
   - Query actions use: validate -> authorize -> load -> project or map -> return.

4. Keep collaborators cohesive.
   - Each extracted class has one reason to change.
   - Prefer small feature-local collaborators such as `Validator`, `Policy`, `Loader`, `Executor`, or `Projector` over one large utility class.

5. Use method size and complexity to prioritize review.
   - Review `Handle(...)` around 40–60 lines. Prioritize methods with more than three branch families or more than two kinds of side effects. The line count is a review trigger. Split by responsibility while preserving transaction and publication order.
   - Split when a method name needs "and" to describe its responsibility.

6. Reuse with the right ownership boundary.
   - If used by one action only, keep it inside that action folder.
   - If reused by multiple actions, move to shared abstraction plus implementation in the correct layer.
   - Never move business behavior into `Controllers`, `Extensions`, or generic `Helpers` to reduce size.

## Standard Internal Structure for Large Actions

Use this sequence in order:

1. Keep the command or query contract unchanged.
2. Split `Handle(...)` into clearly named private phases first.
3. Keep any action-local collaborator as a private nested or internal type in the handler file. Architecture tests accept only the following filenames in action folders.
   - `Commands/<Action>/` accepts `*Command.cs` and `*CommandHandler.cs`. Put a local validator or policy in the latter.
   - `Queries/<Action>/` accepts `*Query.cs` and `*QueryHandler.cs`. Put a local filter or projector in the latter.
4. Keep orchestration order explicit in handler code so transaction and side-effect order is obvious.
5. If logic is reused across multiple actions, move it to the correct shared behavior location, not to `Extensions` or `Controllers`.
6. Consider asynchronous orchestration with a `Guid` and `202 Accepted` for new long-running flows. Preserve existing timing and response contracts.

Never solve a big command by moving behavior to unrelated folders.

## API Write Response Conventions

Apply these defaults to new operations. See the [existing HTTP contracts](solution-cqrs-write-rules.md#existing-http-contracts) for uploads, generation, answer transitions, invitations and Stripe.

- `POST` create -> `201` plus `Guid`
- `PUT` or `PATCH` update -> `200` plus `Guid` or `bool`
- async command request -> `202` plus correlation `Guid`

## API Error Conventions

Use the existing `ApiErrorException` from `Querify.Common.Infrastructure.ApiErrorHandling.Exception`
for every error that can be caused by an API request and should be returned to the caller as a
structured API response.

- missing resource -> `ApiErrorException(..., (int)HttpStatusCode.NotFound)`
- malformed, missing, or invalid request context -> `BadRequest`, `Unauthorized`, or `Forbidden`
  according to the existing middleware and endpoint pattern
- domain or workflow rule rejected by user input -> `UnprocessableEntity`
- duplicate or conflicting resource state -> `Conflict` by default. A duplicate member invitation and an attempt to remove an owner return `BadRequest`. Repeating an identical question or answer source link returns the existing link ID.

Do not throw `InvalidOperationException` from controllers, services, command handlers, or query
handlers for user-correctable API errors. `ApiErrorHandlingMiddleware` catches
`ApiErrorException` and sends `{ ErrorCode, MessageError, Data }` with PascalCase keys.
`Data` is null or a string containing serialized JSON. Other exceptions may reach a different error handler.

Treat the `ApiErrorException` message as a frontend localization contract. Prefer stable,
user-facing English messages that can be used as Portal translation keys. If the message must
include dynamic values such as referenced record IDs or header names, make sure the Portal
maps it in `apps/portal/src/platform/api/api-error.ts` to a stable localized message before it is
shown in a toast or popup. Do not add feature-local exception helpers for this; use the shared
`ApiErrorException` and update the frontend error catalog when the API surface changes.

`InvalidOperationException` remains acceptable for internal invariants that indicate a programming,
configuration, or persistence corruption problem and are not expected to be recovered by changing
the request payload. When a persistence invariant mirrors a request-time rule, validate it first in
the owning API handler with `ApiErrorException` and keep the persistence rule only as a defensive
fallback.

## Required Review Checklist

- project names, solution nesting and namespaces follow the solution layout rules
- command return type is a simple value only, except documented source upload-intent credential creation
- no read-after-write query in command paths
- write endpoints and services do not return read DTOs
- long or complex `Handle(...)` methods were reviewed for responsibility, side-effect order and transaction boundaries
- every extracted class has a single responsibility and clear name
- behavior stays in the owning command or query flow or feature-local collaborators, not controllers, generic helpers, or module persistence entities
- query handlers use no-tracking DTO projections and avoid `Include` unless a documented exception proves it is the cheaper read path
- new query filters, sorts, and relationship lookups have matching indexes and migrations
- action structure follows the standard slicing pattern for commands and queries
- new behavior was added only to the correct folder ownership boundary
- tenant-owned relationship changes update the owning `DbContext/TenantIntegrity` rule
- tests were updated for dependency and contract changes
- no command response wrapper DTO was introduced
- API-facing validation errors use `ApiErrorException`, not `InvalidOperationException`
