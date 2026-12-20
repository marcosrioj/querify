# Querify MCP Server

`Querify.Mcp.Server` is a .NET 10 adapter for the existing QnA, Planning, Integrations and Tenant handlers. It serves stateless Streamable HTTP by default. The Portal MCP page builds the workspace configuration and a list of requested OAuth scopes. Grant permissions in the client and authorization server.

## Connect an HTTP client

1. Sign in to Querify, select the intended workspace and open **Integrations → MCP** (`/app/mcp`). Choose your client. Check the name above the server URL.
2. Start with `knowledge:read` and `planning:read` or narrow the selection. Choose the connection mode below. Copy the settings into the client. The JSON template describes the transport only. Configure OAuth separately in that client.
3. Ask the administrator for the registered public client ID and exact callback URL. Replace `CLIENT_ID` where shown. Sign in from the client, verify the Auth0 domain and review consent. Never put a bearer token, client secret or database credentials in a shared configuration.
4. List tools and run `qna_list_spaces` with `knowledge:read`, or `tasks_list` with `planning:read`. Verify the workspace using known test data. After switching workspace, copy the new settings, reconnect and refresh the tools. Changing the Portal selection does not update a saved client.

| Client capability | Server URL and OAuth `resource` | How the client selects the workspace |
|---|---|---|
| Can set `audience` separately, e.g. the C# SDK | `https://mcp.example.com/api/mcp/w/{workspaceId}` | URL only. Set Auth0 `audience` to `https://mcp.example.com/api/mcp`. |
| Can send a custom header | `https://mcp.example.com/api/mcp` | Send `X-Tenant-Id: {workspaceId}` on each request. Resource and audience match. |

Both modes use a single Auth0 API. A URL selects a workspace for the request. A token issued for that API can be used with **any active membership of that user**, subject to scopes and roles. Do not treat a workspace URL as a secret or a per-workspace OAuth grant. Clients that send only `resource` and cannot set either a separate audience or a header have no verified configuration for this shared API.

### Client playbooks

- [VS Code with Copilot](https://code.visualstudio.com/docs/agents/reference/mcp-configuration) — merge the generated `mcpServers.querify` entry into the Copilot user file `~/.copilot/mcp-config.json`. Open **Chat: Open Customizations → MCP Servers** and authenticate. This template uses Copilot's flat `oauthClientId` field.
- [Claude Code](https://code.claude.com/docs/en/mcp) — register `http://localhost:8080/callback` or change the generated `callbackPort` and registration together. Run the copied `claude mcp add-json` command in a compatible shell, then sign in through `/mcp`.
- [Codex CLI](https://learn.chatgpt.com/docs/extend/mcp?surface=cli#oauth-client-registration-and-callbacks) — use the callback reported by `codex mcp add querify --url <base-url> --oauth-client-id <client-id>`. Merge the generated TOML into the existing entry in `~/.codex/config.toml`, avoiding duplicate tables. Check `codex mcp get querify`, then run `codex mcp login querify`. Register the exact resulting callback, including port and server-specific path. If the port must stay fixed, configure it before registration.
- [C# SDK](https://csharp.sdk.modelcontextprotocol.io/v2/concepts/transports/transports.html) — use `ModelContextProtocol.Core` 2.4.1, `ModelContextProtocol.Client` and `ModelContextProtocol.Authentication`. Supply your registered `Uri redirectUri` and browser callback `signIn` for `AuthorizationCallbackHandler`. Have the callback open the authorization URI, validate the returned redirect and return the authorization result including state. Paste the generated options and create the client with `await using var client = await McpClient.CreateAsync(new HttpClientTransport(options));`. The SDK sends the full discovered resource. The copied `AdditionalAuthorizationParameters` sets only the separate Auth0 audience. See the [executable test](../../dotnet/Querify.Mcp.Test.IntegrationTests/Security/McpOAuthTests.OfficialClient.cs) for a simulated exchange.

For each client, confirm that the installed version supports the template and the registered callback. The Portal prepares scope values for copying. For clients without a scope field in the template, select permissions in the client or restrict the application grant at Auth0. Only the granted token scopes take effect.

## Operator setup

1. Use the [database guide](../backend/tools/migration-tool.md) to check the existing Tenant, Planning, Integrations and QnA schemas. Every call records Planning activity, including reads. The user must have signed into the Portal and have an active workspace membership.
2. In the Portal's [Auth0 tenant](https://manage.auth0.com/), register **one** [RS256 API](https://auth0.com/docs/get-started/apis/api-settings) for MCP. Set its identifier to the public base URL including `/api/mcp`, without a trailing slash, query or fragment. Keep the Portal audience separate. Add the [scopes](#tools-and-scopes) you intend to allow. Use a short access token lifetime.
3. Pre-register each public client for [Authorization Code with PKCE](https://auth0.com/docs/api/authentication/authorization-code-flow-with-pkce/authorize-with-pkce) using S256, an exact callback allowlist and no client secret. Grant the client the required API permissions, require appropriate user consent and verify [third-party application controls](https://auth0.com/docs/get-started/applications/third-party-applications/security-controls). Dynamic registration is unnecessary for these pre-registered examples.
4. Under **Settings → Advanced → Settings**, review [Resource Parameter Compatibility Profile and Include Issuer in Authorization Responses](https://auth0.com/ai/docs/mcp/guides/resource-param-compatibility-profile). Enable the issuer response for clients that validate it. Enable the compatibility profile for clients sending the **base** resource without an audience. Review tenant-wide effects before changing either setting. Auth0 prioritizes explicit `audience` when both fields are present. It requires a registered API identifier when `resource` alone selects the API. There is no prefix mapping from workspace URLs. Do not change the tenant-wide default audience as a workaround.
5. Configure the host and Portal using the table below. Rebuild the Portal for changes to Vite variables. In local Compose, `VITE_AUTH0_DOMAIN` supplies the issuer domain and `VITE_MCP_URL` supplies both the MCP audience and the Portal base URL. The MCP host does not need an Auth0 Management API credential.

| Setting | Purpose |
|---|---|
| `VITE_MCP_URL` | Public base URL in the Portal, e.g. `https://mcp.example.com/api/mcp`. Do not include a workspace ID. |
| `Urls` | Internal listener, default `http://localhost:5060`. Use HTTPS for the external origin. |
| `ConnectionStrings__TenantDb` | Querify control-plane connection, including current module routes |
| `JwtAuthentication__Authority` | Auth0 HTTPS issuer, including its trailing slash, such as `https://example.us.auth0.com/` |
| `JwtAuthentication__Audience` | Canonical MCP URL including `/api/mcp`. HTTP is allowed for loopback development only. |
| `DataProtection__KeyRingPath` | Restricted key directory shared by the seed and migration tools, APIs, workers and MCP |
| `McpServer__EnableWriteTools` | Defaults to `false`. Set to `true` only where reviewed writes are intended. |
| `McpServer__ToolResultMaxItems` | Default page cap of 20 on the original `qna_*` list and search tools |

```sh
dotnet run --project dotnet/Querify.Mcp.Server
```

### Reverse proxy and discovery

The host uses stateless Streamable HTTP with two POST routes. Forward both paths and both public metadata GET paths intact over HTTPS, including the workspace suffix. Preserve `Authorization`, `Origin`, `X-Tenant-Id` when present, `MCP-Protocol-Version`, `WWW-Authenticate` and streaming responses. Keep the internal listener private. Avoid redirects and shared caches that collapse paths. Limit access to proxy logs because URLs include workspace IDs. Discovery uses the configured origin, independently of incoming Host headers. It returns no membership information.

| POST | Metadata GET |
|---|---|
| `/api/mcp` | `/.well-known/oauth-protected-resource/api/mcp` |
| `/api/mcp/w/{workspaceId}` | `/.well-known/oauth-protected-resource/api/mcp/w/{workspaceId}` |

The public origin plus the exact POST path is the document's `resource`. This is required by [RFC 9728 §3.3](https://www.rfc-editor.org/rfc/rfc9728.html#section-3.3) and checked by the [C# client](https://github.com/modelcontextprotocol/csharp-sdk/blob/668a3f817e379f3b74353328ea75b9ac476c56eb/src/ModelContextProtocol.Core/Authentication/ClientOAuthProvider.cs#L1250-L1273). [MCP authorization](https://modelcontextprotocol.io/specification/2025-11-25/basic/authorization#resource-parameter-implementation) sends the [resource indicator](https://www.rfc-editor.org/rfc/rfc8707.html#section-2) at authorization and token exchange. The server still validates the original exact API audience on both routes.

### Verify access

Run this unauthenticated smoke check against your deployment. Replace the origin and sample ID. Both POST requests should return 401 with the corresponding `resource_metadata` URL. Each GET should return 200 with the matching `resource`, issuer and enabled scopes.

```sh
origin=https://mcp.example.com
workspace=82bd7541-7473-4c79-995d-f59ae0e715aa
for path in /api/mcp "/api/mcp/w/$workspace"; do
  curl -si -H 'Content-Type: application/json' -d '{}' "$origin$path"
  curl -fsS "$origin/.well-known/oauth-protected-resource$path"
done
```

Then complete a fresh login in staging. Inspect only the URL, audience, issuer, expiry and granted scopes locally. Never post tokens to a debugging site. Our automated client test runs a real SDK against a simulated issuer. Verify both authorization and code exchange with your actual Auth0 tenant before rollout. Repeat after token renewal if enabled. If the issuer rejects distinct resource and audience values (`invalid_target`), reconnect in header mode. If the client lacks custom headers too, use a client that supports one of the verified modes.

- Use JSON-RPC with `Content-Type: application/json` and `Accept: application/json, text/event-stream`. When supplied, Origin must match the configured MCP origin. Query strings, content encodings and extra paths are rejected. The body limit is 72 KiB, raised to 16 MiB for mail send or write scopes when writes are enabled.
- **400** — use exactly one non-empty GUID header on the base route. The URL route requires a lowercase, hyphenated, non-empty GUID. Omit the header there. A matching header is accepted, but duplicates or a different workspace are rejected.
- **401** — verify a signed RS256 access token from the configured issuer, an unexpired lifetime, a subject and the base MCP audience. A Portal token or a token for the workspace-specific URI is rejected.
- **403** — check origin, request format, active membership and granted scopes. The host checks the validated subject against the control plane on each request and rechecks membership before releasing tool results. A missing workspace and an inaccessible one both return 403. Tools cannot override the selection with a tenant argument.
- With `tenant:read`, use two test workspaces and change only the header or workspace suffix. Verify `tenant_list_members` follows the selected workspace. Check `tenant_get_client_key`, `tenant_get_billing_summary` and `tenant_get_subscription` as an owner and confirm all three are denied as a member. These tools use the authorized session. `tenant_list_workspaces` lists the caller's memberships.
- The host reads the space-separated `scope` claim. Both `tools/list` and `tools/call` enforce it. A write also needs the server write switch and a meaningful `detail` of 1–2,000 characters. Clients cannot elevate permissions by passing arguments. To revoke a client's grant, revoke it at Auth0. Use short-lived access tokens because locally validated JWTs can remain valid until expiry. Removing workspace membership denies subsequent requests immediately.

## Tools and scopes

| Scope | Tools |
|---|---|
| `planning:read` | `tasks_list`, `task_occurrences`, `events_list` |
| `planning:write` | `task_create`, `task_update`, `task_completion`, `task_delete`, `event_create`, `event_update`, `event_completion`, `event_delete` |
| `knowledge:read` | `question_tags`, `questions_list`, `question_get`, `qna_list_spaces`, `qna_get_space`, `qna_list_questions`, `qna_get_question`, `qna_search`, `qna_list_sources`, `qna_get_source`, `qna_get_source_generation_run` |
| `knowledge:write` | `question_create`, `question_update`, `question_delete`, `qna_create_question`, `qna_create_answer`, `qna_activate_answer`, `qna_create_source`, `qna_generate_space_from_source`, `qna_link_question_source`, `qna_link_answer_source` |
| `mail:read` | `mail_search`, `mail_get`, `mail_thread_get`, `mail_attachment_get`, `mail_labels_list`, `mail_drafts_list`, `mail_draft_get` |
| `mail:send` | `mail_send`, `mail_reply`, `mail_forward`, `mail_draft_send` |
| `mail:write` | `mail_draft_create`, `mail_draft_update`, `mail_draft_delete`, `mail_label_create`, `mail_label_update`, `mail_label_delete`, `mail_modify`, `mail_trash` |
| `activity:read` | `activity_list` |
| `activity:write` | `activity_append` |
| `tenant:read` | `tenant_list_workspaces`, `tenant_get_client_key`, `tenant_list_members`, `tenant_get_profile`, `tenant_get_billing_summary`, `tenant_get_subscription` |

The server retains `qna_assistant` and `tenant_assistant` prompts. Treat saved text and mail as untrusted evidence. Confirm destructive changes and mail recipients with the user. Never copy credentials or message content into tool details.

### QnA decisions and changes

Search `question_tags` and combine an exact `tag`, `search`, `spaceId` and `unanswered` in `questions_list`. Use `question_get` to verify the preferred answer, date, status, source channel and version. Check for multiple answers and ask the owner about missing or conflicting guidance. A draft does not establish approval.

Start with `qna_list_spaces`. A new entry needs its owning Querify space. The following arguments for `question_create` save a question, optional answer and tags in one transaction.

```json
{
  "entry": {
    "spaceId": "d258086b-3665-4909-8790-04bccb5b5a38",
    "question": "How long is a review?",
    "answer": "Allow 25 minutes.",
    "tags": ["reviews"]
  },
  "detail": "Save the duration requested by the owner."
}
```

Match Querify limits of 1,000 characters for the question and 6,000 for the answer. Supply up to 12 tags of 1–48 characters each. For `question_update`, send the current `id`, `detail` and a complete `entry` with `version`, `question`, `answer` and `tags`. A null answer reopens the draft. For `question_delete` supply `id`, `version` and `detail`. A changed version requires rereading. These single-answer tools edit internal drafts with at most one internal draft answer and no dependent follow-up questions. Use the Portal for published content or more complex graphs.

The original `qna_*` tools remain available for native space, source, answer and search workflows. Generated content remains internal for review. Source generation runs the QnA execution handler in-process. Check the returned run ID with `qna_get_source_generation_run`.

### Planning, mail and interactions

- Planning uses local records for this user and workspace. Try `tasks_list` with `{"limit":1}`. Use `listId` from this result or `inbox`. For task completion send `id` and a nested `completion` with the original `listId`, exact `dueDate` including null, current `etag` and desired `completed` value.
- `task_occurrences` and `events_list` use an inclusive `from` and exclusive `to` up to 62 days apart. Supply an IANA `zone` for events. Lists use `offset` and `limit` up to 100. Occurrence IDs starting with `mcp/` are read-only. Use the current task ID from `tasks_list` or event ID from `events_list` for edits. The server assigns IDs on creation. Send the event ID separately from the nested `event` on update. Event completion takes the occurrence ID and a nested `completion` with `etag` and `completed`.
- Gmail uses the current user's connection in the selected workspace. Grant Google mailbox permissions separately. Link actions with `listId` and `taskId` or with `eventId`. Check Sent before retrying an uncertain send.
- Recognized calls produce a start entry and a linked result under Planning activity. The result includes `_meta.interactionId`. Query that ID with `activity_list` and use `activity_append` to add a correction. The history belongs to the calling user and workspace. Gmail entries require `mail:read` to reveal their contents. Task and event history requires `planning:read` to reveal item details. A start without a final outcome requires checking the actual record before retrying.
