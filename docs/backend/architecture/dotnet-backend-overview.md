# Querify .NET backend overview

This guide maps each entry point to the identity it accepts and the records it may access. See [solution architecture](solution-architecture.md) for project boundaries and [local development](../tools/local-development.md) for commands, profiles and ports.

## Service catalog

| Host | Identity and responsibility |
|---|---|
| `Querify.Tenant.BackOffice.Api` | Auth0 subject mapped to an existing administrator. Manages tenants, users and billing. |
| `Querify.Tenant.Portal.Api` | Authenticated user profile, workspace membership, billing, Planning and Integrations, including Google client settings and sign-in. |
| `Querify.Tenant.Public.Api` | Verifies Stripe webhook signatures before storing billing events. Authenticates Gmail notifications via Google Pub/Sub. |
| `Querify.QnA.Portal.Api` | Authenticated workspace operations on knowledge, source uploads, generation and activity. Hosts the user notification hub. |
| `Querify.QnA.Public.Api` | Client key for published QnA, question submission, feedback and votes. Use `SearchText` on the question list for title and summary matches. |
| `Querify.Mcp.Server` | OAuth subject, audience, scopes and workspace membership. |
| `Querify.Tenant.Worker.Api` | Billing inbox and Planning email outbox owners on persisted queue entries. |
| `Querify.QnA.Worker.Api` | Tenant-scoped source verification and pending upload expiry. |

## Tenant and user resolution

1. Authentication validates the bearer token. `UserResolutionMiddleware` maps the external subject to a local `User.Id`. Creating a user on first Portal sign-in requires a verified email. BackOffice checks the global administrator role.
2. The Tenant and QnA Portal hosts require authentication and apply `WorkspaceRequired` to every controller by default. `[AccountScoped]` overrides the workspace requirement while keeping authentication.
3. For workspace operations, `TenantResolutionMiddleware` requires exactly one nonempty GUID in `X-Tenant-Id`. A missing or repeated header, an invalid GUID or the all-zero GUID returns 400. `ITenantMembership` checks the active workspace, user and membership on every request. A nonexistent, inactive or deleted workspace and a workspace the caller has not joined all return 403 with `The selected workspace is not available for the current user.`
4. `ISessionService.GetTenantId()` returns the authorized workspace and fails without a resolved context. `GetUserId()` supplies the local user identity. A query parameter cannot override the workspace. Swagger marks the header as required only for workspace operations.
5. Scoped EF registration resolves the module's connection using the authorized workspace. Tenant filters continue to apply even when many workspaces share the same PostgreSQL database. Planning and Integrations additionally enforce the user boundary.

An owner adds a member with a name and email address. If no account exists, the membership references a user whose `ExternalId` is null. The first sign-in binds the verified address to the authenticated subject. A different subject cannot claim the same account. A repeat invitation cannot rename a person or change an existing role.

| Action | Required access |
|---|---|
| Read or update `/api/user/user-profile`, list active memberships with `GET /api/tenant/tenants/get-all` or create a workspace | Signed-in account, no workspace header required |
| Call `GET /version` on either Portal host | Signed-in account, no workspace header required. A build without `build_info.json` (common locally) returns 404 after authentication. |
| Select a workspace, use its QnA resources or list its members | Active membership |
| Read or update Planning or Integrations records | Active membership and the record's user identity |
| Rename the workspace, change edition, manage members, view or rotate the client key, or read billing | Workspace owner |
| Administer users, transfer ownership and configure database routes | Global BackOffice administrator |

Send `{ name, edition }` to `POST /api/tenant/tenants/create` to become the owner of a new workspace (201 with its ID). Use `POST /api/tenant/tenants/update` to update the selected workspace (200 with a boolean). Both requests and member invitations reject a body containing `tenantId` with 400.

Transfer ownership before removing an owner or deleting their account. The Portal derives the role from the selected workspace's `currentUserRole`. The API checks the membership in the control plane on each request. Inviting a new member returns 200 with the membership ID. Inviting an existing member or attempting to remove an owner returns 400.

### Public and provider requests

- QnA Public requires exactly one `X-Client-Key`. `ClientKeyResolutionMiddleware` resolves the active tenant through `ITenantClientKeyResolver` before QnA handlers run. Public access uses the same tenant filters plus the public visibility rules.
- Stripe webhook ingress validates the provider signature. The worker checks saved provider bindings and rejects conflicting tenant metadata.
- Tenant Public accepts `POST /api/integrations/mail/push/{tenantId}/{id}` for the selected tenant and mail profile. It validates the signed Google identity, exact audience, subscription and mailbox, and rechecks the owner's active membership. A tenant header or payload cannot select a different owner.
- [MCP](../../integrations/mcp-server.md) authorizes each invocation and dispatches into the same feature implementations used by the APIs. MCP clients use `/api/mcp` with `X-Tenant-Id` or `/api/mcp/w/{workspaceId}` with an explicit OAuth audience. Both routes use the same MCP audience and membership checks. Each advertises its own protected resource URI.

### Database routing

`TenantDbContext` stores users once and joins them to workspaces through `TenantUser`. A global user role and a workspace membership role have different scopes. The primary product route lives on `Tenant`. The active `TenantConnection` for each module supplies the shared physical route when the workspace's primary module differs. The database enforces at most one current, undeleted route per module. The tenant must be active and the selected route must exist.

`TenantConnectionStringProvider` resolves these routes from the control plane. Only QnA and Planning accept workspace database routes. Changing a workspace name or edition preserves its assigned database. Seed, migration, hosts and workers must use the same `DataProtection__KeyRingPath` or the same default user key ring. Use the [seed tool](../tools/seed-tool.md) for a fresh local database and the [migration guide](../tools/migration-tool.md) for schema ownership.

EF applies the named `Workspace` filter to tenant-owned rows in QnA and Planning. Planning adds the `Owner` filter for the signed-in user. When a query needs deleted occurrences or links, it can disable only `SoftDelete` and keep the identity filters. Control-plane jobs scope each operation using the stored tenant or membership on the work item.

## Feature behavior

### QnA

QnA stores spaces, questions, accepted answers, follow-up links, tags, sources, generation runs, signals and activity. The [domain boundary](qna-domain-boundary.md) describes reusable rules and persistence checks. The authenticated source flow issues an upload intent and presigned object URL. Completion publishes a RabbitMQ message. The [QnA worker](querify-tenant-worker.md#qna-worker) verifies content and reports status. The Portal opens one authenticated connection to `/api/qna/hubs/portal-notifications` for the user's authorized workspaces. Switching the selected workspace does not change the connection URL.

#### Question reads

The two hosts share the list DTO at `GET /api/qna/question`. Both return summaries with pagination and sorting. Neither expands list items via `IncludeAnswers`, `IncludeTags`, `IncludeSources` or `IncludeActivity`. Use `GET /api/qna/question/{id}` for detail.

| Host | List filters | Detail |
|---|---|---|
| Public | `SpaceId`, `SpaceSlug`, `ParentAnswerId` (takes precedence over `HasParentAnswer`) and `SearchText` on title or summary. Portal-only filters have no effect. | `IncludeAnswers`, `IncludeTags` and `IncludeSources` default to true. Disabling sources hides both question and answer citations, including those on the accepted answer. `IncludeActivity` defaults to false. |
| Portal | Also accepts `SourceId`, `TagId`, `AcceptedAnswerId`, `Status` and `Visibility`. Text search also matches context notes and space slugs. | Returns the question, accepted answer when present, tags and question sources. Use the dedicated answer and activity queries for the full collections. |

The client key scopes all public reads to one tenant. Space endpoints return active public spaces. Their `QuestionCount` counts **all undeleted questions** in the space, including internal questions and drafts. Use the filtered question list total for the number of matching public questions. Publication is independent of the parent space. An active public question can appear with its space ID and slug even if the space itself is internal. Restrict the question's own visibility to withdraw it. Public answers and follow-ups must also be active and public.

Public history includes creation, update and activation events and feedback or vote events for currently public records. It includes actor categories and current public titles. It omits actor identifiers, labels, IP addresses, user agents, notes and audit snapshots. Required private string fields stay empty in the shared DTO. [Citation rules](qna-domain-boundary.md#source-links-and-public-citations) also apply to nested answer sources.

#### Portal text edits

The QnA Portal API accepts `PATCH` on the following authenticated routes. Supply the selected workspace in `X-Tenant-Id`. Send one field per request, for example `{"field":"summary","original":"- [ ] Review","text":"- [x] Review"}`. The API compares `original` with the existing string exactly, including indentation, trailing spaces and line breaks. Use the normal create or edit form to populate an absent field.

| Route | Allowed field names and maximum lengths |
|---|---|
| `/api/qna/question/{id}/text` | `summary` (500), `contextNote` (2,000) |
| `/api/qna/answer/{id}/text` | `body` (6,000), `contextNote` (2,000) |
| `/api/qna/space/{id}/text` | `summary` (2,000 at the API, 1,000 in the Portal) |

The transaction protects the comparison and write. A stale source or serialization conflict returns 409. Reload the record before applying another change. An unsupported field, an oversized replacement or a null character returns 422. A missing or out-of-workspace record returns 404. A successful edit returns 200 with the record ID. Question and answer edits record the corresponding update activity. Status, visibility, accepted answers, follow-ups, tags and the record's own sort value stay unchanged. The [Portal reader](../../frontend/architecture/formatted-text.md) handles Markdown in the browser. These routes operate on strings and share the existing workspace authorization rules.

### Planning and Integrations

The Tenant Portal host composes both modules on port 5002. Authenticated operations require the selected `X-Tenant-Id` and live membership. Only Tenant Public on port 5004 serves the [Gmail notification endpoint](../../integrations/gmail-openai.md#enable-incoming-mail). [MCP](../../integrations/mcp-server.md) shares the same feature services.

Planning uses a tenant-routed `PlanningDbContext`. Its `planning` schema defaults to the same physical database as QnA, with its own migration history. The session supplies the tenant and user. Both are part of the query filters, relationship checks and keys. Task lists and calendar records remain private, including when another member has access to the workspace. User changes to tasks and events commit with their activity. Creating a task list adds no entry to the Planning activity feed. The HTTP routes are under `/api/planning`.

| Route | Actions |
|---|---|
| `tasks`, `events` | GET a page, POST a new item |
| `tasks/{id}`, `events/{id}` | GET, PUT or DELETE with the current revision for changes |
| `tasks/{id}/description`, `events/{id}/description` | PATCH one occurrence with `{"etag":"<current revision>","description":"- [x] Review"}` |
| `tasks/{id}/completion`, `events/{id}/completion` | PATCH one occurrence with its etag and completion flag |
| `tasks/{id}/complete-day` | POST the selected and next dates, list and etag. Check that the next task is open before completing the selected day |
| `lists` | POST a list. The task page includes available lists and the default Inbox |
| `activity`, `activity/{id}/notes` | GET filtered history or POST a linked note |

The description PATCH preserves the supplied string including surrounding whitespace and line endings. The limit is 8,192 characters. A change advances the revision and records an update in the owner's activity. The response is 200 with the ID. Read the new etag before the next edit or undo. Other users' records return 404. An edit to the text leaves completion, recurrence, scheduling and reminder delivery unchanged.

Task deadlines are independent of scheduled dates. The dashboard uses the earlier date. Timed events store UTC instants and the original zone. All-day events have an exclusive end date. A recurrence has independent occurrence IDs and a shared series ID. Updating one occurrence leaves the rest unchanged. A stale revision returns 409.

A series retains the original rule, template and first two occurrences when available. `ScheduleWindow.Ensure` materializes missing occurrences on demand, including the next task needed for day completion. With no explicit range, the task window starts on `today` (UTC date by default) and spans 62 days. `from` changes that start and `to` sets an exclusive end. Calendar reads take `from`, `days` and `zone`. Both support windows of up to 366 days.

Only explicit task date bounds filter returned records by `DueDate` (`from` inclusive, `to` exclusive). Without them, overdue, undated and previously materialized later tasks can appear. This is a read-side write exception. A separate context persists generated occurrences and the process can enqueue email reminders in the control plane. It creates no user activity. The indexed occurrence date prevents duplicate generation, including after moving or deleting an occurrence.

Use `events?withReminders=true` for open events with explicit reminders and `activity?changesOnly=true` for edits and deletions. The Portal shows popups while the workspace is open. The [Tenant worker](querify-tenant-worker.md#planning-reminders) can deliver scheduled email reminders. Local Compose uses `PLANNING_EMAIL_REMINDERS_ENABLED=true` to opt in.

Integrations uses the `integrations` schema in the control-plane database. It checks both memberships on a credential copy. Encrypted provider state stays out of the Planning database. Planning does not require Calendar or Tasks permissions. Provider callbacks route through the owning feature before any change to a schedule.
