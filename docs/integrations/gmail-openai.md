# Gmail and OpenAI

An integration belongs to one user in one workspace. Switching workspaces selects a different connection and different preferences. Planning stores its own tasks, events, lists and activity. It needs neither a Google account nor an OpenAI subscription.

For mailbox access, start with [Connect Gmail](#connect-gmail). To receive notifications, [enable incoming mail](#enable-incoming-mail). A [step-by-step guide in Brazilian Portuguese](../business/gmail.md) covers both.

## First installation

The Tenant Portal API hosts authenticated Gmail and OpenAI operations. The Tenant Public API receives signed Gmail push requests. Apply the Tenant, Planning and Integrations schemas with the [migration tool](../backend/tools/migration-tool.md) before using the Portal. Integrations keeps its schema and migration history in the Tenant PostgreSQL database. The authenticated endpoints use the Portal bearer token and `X-Tenant-Id`.

Use the same Tenant database and Data Protection keys in Tenant Portal, Tenant Public and the [MCP server](mcp-server.md). Each user enters Google client credentials and the optional public API URL directly in the selected workspace. There is no shared Google client or push URL fallback. Keep secrets out of browser environment variables.

| Server environment key | Purpose |
|---|---|
| `Integrations__PortalOrigin` | Exact Portal origin without a path, such as `http://localhost:5500` for local use. Use HTTPS in hosted installations. |
| `DataProtection__KeyRingPath` | Shared persistent ASP.NET Core Data Protection directory, readable and writable only by these service identities. If omitted, ASP.NET uses its default key ring, which can differ between containers. Preserve the ring when rebuilding the application. Protect it with filesystem permissions and encrypted storage, and back it up separately from the database. |
| `Integrations__ChatGpt__Local` | Disabled by default. For local ChatGPT mail classification, set this to `true` and set `Integrations__PortalOrigin` to the loopback Portal origin in **both** native processes, Tenant Portal and Tenant Public. |

A profile is encrypted with a purpose bound to its user, tenant, record ID and provider. Queries filter by both tenant and user. The API verifies current membership against the control plane, including on both sides of a copy. The API never returns saved client secrets, API keys or refresh tokens.

### Local Docker Compose

Follow the [container bootstrap](../backend/tools/local-development.md). The default Portal origin is `http://localhost:5500`. All .NET hosts and seed share the `protection-keys` volume. Keep the keys when recreating services to preserve access to module routes and provider credentials.

For MCP, the Querify team configures the [shared API and authorization policy](mcp-server.md#operator-setup) once per environment. Set `VITE_AUTH0_DOMAIN` and `VITE_MCP_URL` consistently across the browser and the backend. From the repository root, start the Portal API, the Public API for push and the optional MCP server.

```sh
docker compose -f devops/local/docker/compose.yml up -d --build querify.tenant.portal.api querify.tenant.public.api querify.mcp.server
```

MCP defaults to read tools on `http://localhost:5060/api/mcp`. Stop it with `docker compose -f devops/local/docker/compose.yml stop querify.mcp.server`. Recreate the frontend when its settings change. The local ChatGPT callback requires running the Tenant Portal API directly on the browser host. Use a Platform key in Docker.

For a native installation, the Portal shows the status reported by Tenant Portal. Tenant Public runs classification when Gmail sends a push. If only Tenant Portal enables local ChatGPT, the card can show **Ready** while Tenant Public records classification failures. Check both configurations before enabling sorting. Review affected mail manually because a message marked as handled before inference has no automatic retry.

## Connect Gmail

1. Choose the destination workspace. Open **Integrations → Gmail → Google OAuth** and copy **Redirect URI**. This is the Portal origin followed by `/app/integrations/gmail`, for example `http://localhost:5500/app/integrations/gmail`.
2. In Google Cloud, use [Personal mode](https://support.google.com/cloud/answer/15544987) for a new project restricted permanently to its creator, or [configure consent](https://developers.google.com/workspace/guides/configure-oauth-consent) in your project. For an external app in testing, add the mailbox under **Audience → Test users**. Enable the [Gmail API](https://console.cloud.google.com/apis/library/gmail.googleapis.com) in the project.
3. Create a [Web application OAuth client](https://support.google.com/cloud/answer/15549257?hl=en) in the wizard or under **Google Auth Platform → Clients**. Add the exact copied value to **Authorized redirect URIs**. Keep the client ID and secret together in a secure place when Google displays them. For an AI agent or MCP integration, follow Google's guidance on dedicated agent clients.
4. Paste **Client ID** and **Client secret** in Querify. Leave **Public API URL** empty for mailbox access alone, or supply the [Tenant Public base URL](#enable-incoming-mail). Choose **Save**. When editing the same client ID, leave the secret blank to keep the saved value.
5. Choose **Sign in · Google**. Complete consent in the same tab and workspace within ten minutes. Check **Connected** and the expected email. Access requires `gmail.readonly` and `gmail.send`. Grant `gmail.modify` for drafts, labels and mailbox changes. See [Gmail scopes](https://developers.google.com/workspace/gmail/api/auth/scopes) for the corresponding Google consent settings.

**Copy connection** imports your Gmail grant from another active workspace. First save the same client ID and matching secret in the destination. Copying preserves the destination's Google settings and excludes the source's push address, subscription, watch, history and sorting preferences. With a different client ID, sign in directly.

The server binds OAuth state and the PKCE verifier to the user and workspace. The signed-in Portal submits the authorization code once. `PUT /api/integrations/mail/google` accepts `clientId`, `clientSecret` and nullable `pushOrigin`. `GET /api/integrations/mail` returns `googleClientId`, `googleClientSecretSet`, `googleRedirectUri`, `pushOrigin`, `pushEndpoint` and mailbox status. These are authenticated Tenant Portal requests.

### Use or disconnect a mailbox

Use [MCP](mcp-server.md) to search, read messages, conversations and attachments, send, reply, forward, manage drafts and labels, change read status, stars or importance, archive, move to Trash or restore. Optional task and event links are checked before Gmail writes. Querify composes plain text with up to 50 recipients and ten attachments totalling 10 MiB after decoding. The request limit is 16 MiB. For an existing Gmail draft, `mail_draft_send` validates the request and sends by draft ID. Gmail sends the saved content without Querify reapplying its composition limits. Check the draft in Gmail before sending. If delivery is uncertain, check **Sent** before trying again.

**Disconnect** clears the local Gmail grant and notification state and replaces the push URL while keeping your Google settings. **Remove settings** (`DELETE /api/integrations/mail/google`) also erases the saved client and public API URL. To stop a watch explicitly, choose **Stop** before disconnecting. When the mailbox is shared, stopping disables local processing to protect other destinations. Google may keep a watch until it expires. Revoking the app in your Google account can invalidate other copies.

Private Planning activity records outgoing changes, including user-supplied text, recipients, subject, filenames, types, sizes and Gmail identifiers. Querify excludes attachment contents and quotations it appends to replies and forwards. For a draft read from Gmail, history accepts only inline plain text without `In-Reply-To` or `References` headers. It omits draft bodies with lines starting with `>` or standard English original or forwarded message separators. When the previous body is unavailable or omitted, an edit also omits the replacement body to avoid copying a quotation back into history. Unmarked text can still appear in history. These rules affect new activity entries only. Values resembling credentials are redacted. An unconfirmed history write after a successful operation leaves the Gmail receipt intact and sets `Querify-Activity: unconfirmed` where the HTTP response allows it.

## Choose an OpenAI connection

ChatGPT and OpenAI Platform support the same mail classification and Planning outcomes. Each user chooses one source per workspace. Under **Integrations → OpenAI**, connect or copy a credential, pick a model and choose **Activate** on that card. Choose a reasoning level when the ChatGPT model lists one. The status above the cards and the Gmail sorting panel identify the selected connection, even when it shows **Not available**.

Connecting a credential, copying one, disconnecting or exhausting a quota never selects the other source. A new user starts without a selection. Only `PUT /api/integrations/openai/settings` activates a provider. A missing or unusable selection needs attention before sorting can work.

- **OpenAI Platform** works with an API key that can list models and create Responses. Saving the key checks it against the model catalogue. Saving the model runs one small, billable schema check. Removing the key clears the local copy. Revoke the key at OpenAI to disable all copies.
- **ChatGPT** uses the [local app sign-in flow](https://developers.openai.com/siwc/token-sharing-open-source). The card explains availability. Sign-in requires the local option and a Portal origin using localhost or 127.0.0.1. The API and browser must run on the same computer with TCP port 1456 available. The temporary HTTP listener binds to 127.0.0.1 for up to five minutes. It redirects the authorization response to the configured local Portal in a fragment. The authenticated callback consumes the saved state, checks the PKCE exchange and validates the signed ID token, audience, issuer, nonce and account before saving the connection. Hosted deployments cannot receive this loopback callback. They support Platform keys.

**Copy connection** imports only your credential from another active workspace you belong to. Choose the destination card first. OpenAI copy requests contain `sourceTenantId` and `provider` (`chatgpt` or `platform`). The destination keeps its own provider selection and model settings. Check that the new credential can use the saved model. Gmail watches, message history, failures, triage preferences and Planning records stay in their original workspace. Platform key copies are encrypted independently. Copies of a ChatGPT connection share the same user's rotating token registration and keep separate model settings. Disconnecting the last link attempts remote revocation. When the destination already links to a different ChatGPT registration (`HostId`), choose **Disconnect** there before copying. This also applies to two registrations for the same account. An expired registration can show **Disconnected** and still offer **Disconnect** to clear the link (`chatGpt.linked` is true while `chatGpt.connected` is false).

## Enable incoming mail

1. In **Google OAuth**, enter the **Public API URL** supplied by your operator, for example `https://public.example.org`. Use the Tenant Public HTTPS base including any gateway prefix. Omit credentials, query, fragment, route and IDs. Save to get your **Push endpoint**. Querify appends `/api/integrations/mail/push/{tenantId}/{id}` automatically. The first ID is the workspace. The second identifies your mail profile in that workspace. Copy the full URL and check the workspace and mailbox before continuing.
2. In the [same project as the OAuth client](https://developers.google.com/workspace/gmail/api/reference/rest/v1/users/watch), enable Pub/Sub and create a topic. Grant **Pub/Sub Publisher** on that topic to `gmail-api-push@system.gserviceaccount.com`, as described in [Gmail push setup](https://developers.google.com/workspace/gmail/api/guides/push).
3. Create an [authenticated push subscription](https://docs.cloud.google.com/pubsub/docs/authenticate-push-subscriptions) on the topic. Keep the wrapped JSON envelope. Enable authentication and choose a dedicated service account in the subscription's project. Paste the copied URL into **both** the push endpoint and the OIDC audience, including the path and without an extra slash. The subscription creator needs `iam.serviceAccounts.actAs` on the account. The Pub/Sub service agent needs permission to mint its ID tokens.
4. In Querify enter the full topic (`projects/PROJECT/topics/TOPIC`), subscription (`projects/PROJECT/subscriptions/SUBSCRIPTION`) and service account email together. Choose a Planning list and time zone. Leave sorting off for a delivery-only test. Save and choose **Listen** or **Renew**.
5. Check **Last verified push**. [Gmail sends an initial notification on a successful watch](https://developers.google.com/workspace/gmail/api/guides/push). **Active** describes the Gmail watch and expiration. **Verified** requires a signed delivery to this destination after the latest test, even when there are no new messages. The Portal checks for a short period, then offers manual refresh. If needed, send a new message from a different mailbox and refresh. The URL does not accept unsigned test requests.
6. Activate the desired OpenAI connection before enabling **Sort incoming mail**. A small model with low reasoning effort can reduce cost. When sorting is off, notifications advance the cursor without classification. Earlier messages are not replayed. Renew manually before expiration if the inbox is quiet. On new mail during the last three days of a watch, Querify attempts renewal.

## Changing destinations and diagnosing pending delivery

### Gateway setup

Forward `POST /api/integrations/mail/push/{tenantId}/{id}` to **Tenant Public** (local port 5004). Preserve both route IDs, the JSON body and the Google `Authorization` header. Strip only a gateway prefix. Route other authenticated mail operations to Tenant Portal (5002). For local testing, use a public HTTPS tunnel to Tenant Public with a [trusted certificate](https://docs.cloud.google.com/pubsub/docs/create-push-subscription). The local Portal URL can still be the OAuth callback. Google cannot deliver notifications directly to loopback.

Tenant Public checks the tenant and profile pair, saved subscription, configured endpoint, Google signature, exact audience, verified service account, expiry and mailbox. It resolves the owner from storage and checks active membership before allowing access to that workspace. A tenant header or message body cannot select the owner. Indexed digests support conflict checks without exposing other users' settings.

### Upgrade from global configuration

1. Check that the existing Integrations migration `GmailPushRouting` is applied. Per-user settings reuse the encrypted profiles in the current schema.
2. Deploy both API hosts, route incoming deliveries to Tenant Public and remove obsolete Google client and push settings from deployment configuration. Never distribute a former server secret to users.
3. Each user must save their own Google client and optional public API URL in each workspace. The form can show the original client ID from an existing grant. Saving that ID with a valid secret lets the grant resume. A different client requires a new sign-in. **Remove settings** also clears a previous connection without requiring a new secret.
4. Compare the generated URL with the existing subscription's endpoint and audience. Update both in Google Cloud, save the Pub/Sub fields in Querify and start or renew delivery. Confirm a fresh **Verified** result for each destination.

### Troubleshooting

| Situation | Action |
| --- | --- |
| `redirect_uri_mismatch` | Copy the Portal redirect URI into the correct web client's authorized redirects. [Google requires an exact match](https://developers.google.com/identity/protocols/oauth2/web-server), including scheme, case, port and trailing slash. |
| Sign-in fails or expires | Verify the client ID and secret are a pair. Check the mailbox's eligibility under Audience. [External apps in Testing](https://developers.google.com/identity/protocols/oauth2#expiration) with these Gmail scopes require new consent after seven days. |
| Change OAuth credentials | A new client ID requires its own secret and resets the mailbox and push URL. Sign in again. To [rotate a secret](https://support.google.com/cloud/answer/15549257?hl=en) for the same ID, update it in every workspace using that client, verify access and disable the former secret in Google. Restart any pending sign-in. |
| Changed host, tunnel or gateway prefix | Update **Public API URL** and save. Copy the new URL into the existing subscription's endpoint **and** audience, save the Pub/Sub settings in Querify, then start or renew and check for a fresh delivery. |
| Same mailbox in another workspace or under another user | Keep the same Gmail topic and create a distinct push subscription per destination. Never repoint another workspace's subscription. Each workspace has its own cursor, model, usage and Planning records. Enabling sorting in both may charge twice for one message. |
| Reconnecting or changing accounts | Reauthorizing the same mailbox keeps its profile. Switching mailboxes or disconnecting and reconnecting creates a new URL. Check the displayed account, update both Google fields and test again. Remove abandoned subscriptions in Google Cloud to avoid retries. |
| Subscription in use or conflicting topics | Choose a new subscription. For a topic change, coordinate the destinations for that mailbox. Stop each affected watch, clear all three Pub/Sub fields and save before configuring the shared topic. Stopping alone preserves the reservation. |
| Pending delivery | Confirm that the public HTTPS route is reachable and forwards the bearer token. Compare all three fields, endpoint and audience against the intended subscription. Review Google push delivery errors and the user's workspace membership. A delivery for another mailbox does not verify this connection. |

Gmail sends personal mail through the connected Google account. Only the Querify system worker uses the installation's SMTP configuration for system notices to eligible users. See the [system SMTP configuration](../backend/architecture/querify-tenant-worker.md#tenant-worker).

## Classification and message handling

Gmail history drives a bounded review. Spam, Trash, sent messages, drafts, promotions, social updates, forums and mail from the owner are excluded before inference. Eligible messages send selected headers, the time zone and at most 12,000 body characters to OpenAI. The request uses a strict JSON schema with streaming enabled and provider storage disabled through `store: false`. The model treats email as untrusted data. It can suggest a task, a confirmed event or no action. Only validated suggestions become local Planning records. Timed events default to one hour and all-day events use an exclusive end date. Notes include the sender, subject, receipt time and a link to Gmail. Incoming message bodies and files are never archived.

The processor marks each message before classification and uses a stable per-mailbox/message identifier in Planning. Duplicate pushes and repeated message IDs do not cause duplicate records. It keeps up to 500 handled IDs and 20 recent failures. Failed or uncertain inferences are not automatically retried. Review failed messages in Gmail. A 503 for an unfinished batch asks Pub/Sub to continue delivery. A stale Gmail history cursor resumes at the latest position and reports the gap.

## Verification

Run `dotnet test dotnet/Querify.Integrations.Portal.Test.IntegrationTests` and `dotnet test dotnet/Querify.Tenant.Public.Test.IntegrationTests`. The suites use isolated relational databases, synthetic HTTP responses, signed fixture identities and a temporary loopback listener for local ChatGPT sign-in. Live Google consent, actual Pub/Sub delivery and billable inference require separately configured provider accounts.
