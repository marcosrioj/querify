# Querify MCP Server

`Querify.Mcp.Server` is a .NET 10 adapter for the existing QnA, Planning, Integrations and Tenant handlers. It serves stateless Streamable HTTP by default. The Portal MCP page builds the workspace configuration and a list of requested OAuth scopes. Grant permissions in the client and authorization server.

## Connect an HTTP client

1. Run the [database migrations](../backend/tools/migration-tool.md) for Tenant, Planning, Integrations and QnA. Every tool call uses Planning activity storage, including reads. Confirm that the user has signed in through the Querify Portal and belongs to an active workspace.
2. In the Portal's Auth0 tenant, register a separate API for MCP using RS256. Use its complete public URL as the identifier, for example `https://mcp.example.com/api/mcp`. Register the scopes below. Pre-register the MCP client with its exact callback URI, enable Authorization Code with PKCE (S256) and configure user consent for the requested scopes. The MCP server accepts signed access tokens for this resource only. It never issues its own keys.
3. Set the environment variables below on the server. Set Portal `VITE_MCP_URL` to the public resource URL. Keep database credentials and the Data Protection key ring on the server. Use the same key ring as the Portal for encrypted integrations.
4. Start the MCP host. Serve the public endpoint and metadata route through HTTPS. The default listener is loopback on port 5060. Set `Urls` when deploying behind a trusted reverse proxy. Keep the internal listener private and forward Authorization and X-Tenant-Id.
5. Copy the workspace configuration from the Portal. Use an OAuth client that can attach a custom header and request the correct resource. Set the resource and, if required by the authorization server, the audience to the exact MCP URL. Use the client's sign-in action. Begin with read access and review the consent screen. Rediscover tools after changing permissions.

| Server setting | Purpose |
|---|---|
| `ConnectionStrings__TenantDb` | Querify control-plane connection, including current module routes |
| `JwtAuthentication__Authority` | Auth0 HTTPS issuer, including its trailing slash, such as `https://example.us.auth0.com/` |
| `JwtAuthentication__Audience` | Canonical MCP URL including `/api/mcp`. HTTP is allowed for loopback development only. |
| `DataProtection__KeyRingPath` | Restricted key directory shared by the seed and migration tools, APIs, workers and MCP |
| `McpServer__EnableWriteTools` | Defaults to `false`. Set to `true` only where reviewed writes are intended. |
| `McpServer__ToolResultMaxItems` | Default page cap of 20 on the original `qna_*` list and search tools |

```sh
dotnet run --project dotnet/Querify.Mcp.Server
```

A synthetic client configuration follows. Each MCP request needs the workspace header and an access token managed by the OAuth client.

```json
{
  "mcpServers": {
    "querify": {
      "url": "https://mcp.example.com/api/mcp",
      "headers": { "X-Tenant-Id": "82bd7541-7473-4c79-995d-f59ae0e715aa" }
    }
  }
}
```

Keep the resource and endpoint at `/api/mcp`. Clients must support `X-Tenant-Id`. Appending a workspace path while keeping the shared resource breaks [protected resource validation](https://www.rfc-editor.org/rfc/rfc9728.html#section-3.3). The [C# SDK 2.4.1](https://github.com/modelcontextprotocol/csharp-sdk/blob/668a3f817e379f3b74353328ea75b9ac476c56eb/src/ModelContextProtocol.Core/Authentication/ClientOAuthProvider.cs#L1250-L1273) rejects that intermediate path prefix.

### Verify access

- `GET /.well-known/oauth-protected-resource/api/mcp` returns the resource, authorization server, supported scopes and bearer method. An unauthenticated `POST /api/mcp` returns 401 with this metadata URL in the Bearer challenge. Configure authorization server discovery and client registration at Auth0.
- Send JSON-RPC using `Content-Type: application/json` and `Accept: application/json, text/event-stream`. A supplied Origin must match the configured resource origin. Query strings and content encodings are rejected. The request limit is 72 KiB, raised to 16 MiB for clients allowed to send or manage mail with writes enabled.
- An invalid token, wrong audience or expired token returns 401. A missing or malformed workspace header returns 400. The access check maps the validated `sub` claim to an existing Querify user and verifies active membership for each request. Missing scope grants, a disallowed origin or unavailable workspace return 403. The workspace comes exclusively from the validated header. Tool calls cannot supply a tenant ID. Only the owner can read the client key or billing information. Membership is rechecked before returning tool results.
- With `tenant:read`, use two test workspaces and change only the header. Verify `tenant_list_members` follows the selected workspace. Check `tenant_get_client_key`, `tenant_get_billing_summary` and `tenant_get_subscription` as an owner and confirm all three are denied as a member. These tools use the authorized session. `tenant_list_workspaces` lists the caller's memberships.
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
