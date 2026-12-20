# Gmail and OpenAI

An integration belongs to one user in one workspace. Switching workspaces selects a different connection and different preferences. Planning stores its own tasks, events, lists and activity. It needs neither a Google account nor an OpenAI subscription.

## First installation

The existing Tenant Portal API hosts both features. Apply the Tenant, Planning and Integrations schemas with the [migration tool](../backend/tools/migration-tool.md) before using the Portal. Integrations keeps its schema and migration history in the Tenant PostgreSQL database. The authenticated endpoints use the Portal bearer token and `X-Tenant-Id`. No mailbox polling service, extra database server or additional application host is required.

Supply these configuration keys through the server environment. Use the same Tenant database, Google client and Data Protection keys in the Portal API and the [MCP server](mcp-server.md). Do not place secrets in browser environment variables.

| Server environment key | Purpose |
|---|---|
| `Integrations__PortalOrigin` | Exact Portal origin without a path, such as `http://localhost:5500` for local use. Use HTTPS in hosted installations. |
| `Integrations__Google__ClientId` | Google OAuth web application ID. |
| `Integrations__Google__ClientSecret` | The corresponding web client secret. |
| `Integrations__Google__PushOrigin` | Public HTTPS base URL for Tenant Portal API, including any gateway path prefix. Exclude credentials, query parameters, fragments and the mail route. The gateway must forward the route and Authorization header. Only needed for incoming notifications. |
| `DataProtection__KeyRingPath` | Shared persistent ASP.NET Core Data Protection directory, readable and writable only by these service identities. If omitted, ASP.NET uses its default key ring, which can differ between containers. Preserve the ring when rebuilding the application. Protect it with filesystem permissions and encrypted storage, and back it up separately from the database. |
| `Integrations__ChatGpt__Local` | Optional `true` for an eligible locally hosted installation with a loopback Portal origin. Defaults to disabled. |

A profile is encrypted with a purpose bound to its user, tenant, record ID and provider. Queries filter by both tenant and user. The API verifies current membership against the control plane, including on both sides of a copy. The API returns connection status and a masked key hint. It never returns saved API keys or refresh tokens.

### Local Docker Compose

Follow the [container bootstrap](../backend/tools/local-development.md) and export the Google settings and Portal origin in the shell or use an environment file outside the repository. The default Portal origin is `http://localhost:5500`. All .NET hosts and seed share the `protection-keys` volume. Keep the keys when recreating services to preserve access to module routes and provider credentials.

For MCP, the Querify team configures the [shared API and authorization policy](mcp-server.md#operator-setup) once per environment. Set `VITE_AUTH0_DOMAIN` and `VITE_MCP_URL` consistently across the browser and the backend. From the repository root, start the Portal API and optional MCP server.

```sh
docker compose -f devops/local/docker/compose.yml up -d --build querify.tenant.portal.api querify.mcp.server
```

MCP defaults to read tools on `http://localhost:5060/api/mcp`. Stop it with `docker compose -f devops/local/docker/compose.yml stop querify.mcp.server`. Recreate the frontend when its settings change. The local ChatGPT callback requires running the API directly on the browser host. Use a Platform key in Docker.

## Connect Gmail

1. In the Google Cloud project, enable the Gmail API. Configure consent and register a [web application OAuth client](https://developers.google.com/identity/protocols/oauth2/web-server) with a redirect URI equal to the Portal origin followed by `/app/integrations/gmail`.
2. Choose **Integrations → Gmail** and sign in. The server binds the state and PKCE verifier to your workspace and account for ten minutes. The signed-in Portal sends the authorization code back once. Access requires `gmail.readonly` and `gmail.send`. Grant `gmail.modify` for drafts, labels and mailbox changes. No Calendar, Tasks or full mailbox deletion scope is requested.
3. Use [MCP](mcp-server.md) to search, read messages, conversations and attachments, send, reply, forward, manage drafts and labels, change read status, stars or importance, archive, move to Trash or restore. Optional task and event links are checked before Gmail writes. Messages use plain text. The limits are 50 recipients, ten attachments totalling 10 MiB after decoding, and a 16 MiB request. If delivery is uncertain, check **Sent** before trying again.
4. **Disconnect** removes this workspace's local credentials and notification state. Google may retain access or keep an existing watch until it expires. Revoke the client in your Google account to revoke all copies. To stop a watch explicitly, stop notifications before disconnecting. When this user has a Gmail connection in another workspace, stopping disables local processing to avoid breaking that other connection.

Private Planning activity records outgoing changes, including the text the user supplied, recipients, subject, filenames, types, sizes and Gmail identifiers. It excludes attachment contents and the quoted part of replies. Values resembling credentials are redacted. An unconfirmed history write after a successful operation leaves the Gmail receipt intact and sets `Querify-Activity: unconfirmed` where the HTTP response allows it.

## Choose an OpenAI connection

ChatGPT and OpenAI Platform support the same mail classification and Planning outcomes. Each user chooses one source per workspace. Under **Integrations → OpenAI**, connect or copy a credential, pick a model and choose **Activate** on that card. Choose a reasoning level when the ChatGPT model lists one. The status above the cards and the Gmail sorting panel identify the selected connection.

Connecting a credential, copying one, disconnecting or exhausting a quota never selects the other source. A new user starts without a selection. Only `PUT /api/integrations/openai/settings` activates a provider. A missing or unusable selection needs attention before sorting can work.

- **OpenAI Platform** works with an API key that can list models and create Responses. Saving the key checks it against the model catalogue. Saving the model runs one small, billable schema check. Removing the key clears the local copy. Revoke the key at OpenAI to disable all copies.
- **ChatGPT** uses the [local app sign-in flow](https://developers.openai.com/siwc/token-sharing-open-source). The card explains availability. Sign-in requires the local option and a Portal origin using localhost or 127.0.0.1. The API and browser must run on the same computer with TCP port 1456 available. The temporary HTTP listener binds to 127.0.0.1 for up to five minutes. It redirects the authorization response to the configured local Portal in a fragment. The authenticated callback consumes the saved state, checks the PKCE exchange and validates the signed ID token, audience, issuer, nonce and account before saving the connection. Hosted deployments cannot receive this loopback callback. They support Platform keys.

**Copy connection** imports only your credential from another active workspace you belong to. Choose the destination card first. OpenAI copy requests contain `sourceTenantId` and `provider` (`chatgpt` or `platform`). The destination keeps its own provider selection and model settings. Check that the new credential can use the saved model. Gmail watches, message history, failures, triage preferences and Planning records stay in their original workspace. Platform key copies are encrypted independently. Copies of a ChatGPT connection share the same user's rotating token registration and keep separate model settings. Disconnecting the last link attempts remote revocation. Disconnect a different target ChatGPT account before replacing it.

## Enable incoming mail

1. In the Gmail OAuth client's Google Cloud project, follow the [Gmail push setup](https://developers.google.com/workspace/gmail/api/guides/push). Enable Pub/Sub, create a topic and grant publisher permission on that topic to `gmail-api-push@system.gserviceaccount.com`.
2. Select the destination workspace. In **Integrations → Gmail**, connect the intended mailbox and check the workspace name and email above **Push endpoint**. Copy the complete HTTPS URL. Without a public `Integrations__Google__PushOrigin` the Portal cannot display a usable destination.
3. In Google Cloud Pub/Sub create an [authenticated push subscription](https://cloud.google.com/pubsub/docs/authenticate-push-subscriptions) on that topic. Keep the wrapped JSON envelope and choose a dedicated service account for signed push. Paste the exact URL into **both** the push endpoint and the OIDC audience, including the path and without an extra slash. Allow Pub/Sub to sign for this account.
4. In Querify enter the full topic (`projects/PROJECT/topics/TOPIC`), subscription (`projects/PROJECT/subscriptions/SUBSCRIPTION`) and service account email together. Choose a Planning list and time zone. Leave sorting off for a delivery-only test. Save and choose **Listen** or **Renew**.
5. Check **Last verified push**. [Gmail sends an initial notification on a successful watch](https://developers.google.com/workspace/gmail/api/guides/push). **Active** describes the Gmail watch and expiration. **Verified** requires a signed delivery to this destination after the latest test, even when there are no new messages. The Portal checks for a short period, then offers manual refresh. If needed, send a new message from a different mailbox and refresh. The URL does not accept unsigned test requests.
6. Activate the desired OpenAI connection before enabling **Sort incoming mail**. A small model with low reasoning effort can reduce cost. When sorting is off, notifications advance the cursor without classification. Earlier messages are not replayed. Renew manually before expiration if the inbox is quiet. On new mail during the last three days of a watch, Querify attempts renewal.

## Changing destinations and diagnosing pending delivery

The only push route is `POST /api/integrations/mail/push/{tenantId}/{id}`. The last segment identifies the user's mail profile. The API checks the tenant and profile pair, saved subscription, configured endpoint, Google signature, exact audience, verified service account, expiry and mailbox. It resolves the owner from storage and checks active membership before allowing access to that workspace. A tenant header or message body cannot select the owner. Indexed digests support conflict checks without exposing other users' settings.

| Situation | Action |
| --- | --- |
| Existing installation or changed host, tunnel or gateway prefix | Apply the Integrations migration `GmailPushRouting` once per installation. For each configured mailbox and workspace, copy the current URL, edit the existing Pub/Sub subscription's endpoint **and** audience, save the settings in Querify, then renew and check for a fresh delivery. Previous URLs are invalid. |
| Same mailbox in another workspace or under another user | Keep the same Gmail topic and create a distinct push subscription per destination. Never repoint another workspace's subscription. Each workspace has its own cursor, model, usage and Planning records. Enabling sorting in both may charge twice for one message. |
| Reconnecting or changing accounts | Reauthorizing the same mailbox keeps its profile. Switching mailboxes or disconnecting and reconnecting creates a new URL. Check the displayed account, update both Google fields and test again. Remove abandoned subscriptions in Google Cloud to avoid retries. |
| Subscription in use or conflicting topics | Choose a new subscription. For a topic change, coordinate the destinations for that mailbox. Stop each affected watch, clear all three Pub/Sub fields and save before configuring the shared topic. Stopping alone preserves the reservation. |
| Pending delivery | Confirm that the public HTTPS route is reachable and forwards the bearer token. Compare all three fields, endpoint and audience against the intended subscription. Review Google push delivery errors and the user's workspace membership. A delivery for another mailbox does not verify this connection. |

Gmail sends personal mail through the connected Google account. Only the Querify system worker uses the installation's SMTP configuration for system notices to eligible users. See the [system SMTP configuration](../backend/architecture/querify-tenant-worker.md#tenant-worker).

## Classification and message handling

Gmail history drives a bounded review. Spam, Trash, sent messages, drafts, promotions, social updates, forums and mail from the owner are excluded before inference. Eligible messages send selected headers, the time zone and at most 12,000 body characters to OpenAI. The request uses a strict JSON schema with streaming enabled and provider storage disabled through `store: false`. The model treats email as untrusted data. It can suggest a task, a confirmed event or no action. Only validated suggestions become local Planning records. Timed events default to one hour and all-day events use an exclusive end date. Notes include the sender, subject, receipt time and a link to Gmail. Incoming message bodies and files are never archived.

The processor marks each message before classification and uses a stable per-mailbox/message identifier in Planning. Duplicate pushes and repeated message IDs do not cause duplicate records. It keeps up to 500 handled IDs and 20 recent failures. Failed or uncertain inferences are not automatically retried. Review failed messages in Gmail. A 503 for an unfinished batch asks Pub/Sub to continue delivery. A stale Gmail history cursor resumes at the latest position and reports the gap.

## Verification

Run `dotnet test dotnet/Querify.Integrations.Portal.Test.IntegrationTests`. The suite uses isolated relational databases, synthetic HTTP responses, signed fixture identities and a temporary loopback listener for local ChatGPT sign-in. Live Google consent, actual Pub/Sub delivery and billable inference require separately configured provider accounts.
