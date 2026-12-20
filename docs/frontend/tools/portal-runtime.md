# Portal Runtime

## Purpose

Run `apps/portal` with Vite or as a local container. Use the same API origins and Auth0 client in either setup.

## Environment variables

Copy `apps/portal/.env.example` to `.env` and configure the Portal client values.

| Variable | Meaning |
|---|---|
| `VITE_PORTAL_TENANT_API_URL` | Tenant Portal API base URL |
| `VITE_PORTAL_QNA_API_URL` | QnA Portal API base URL. Also used for the Portal SignalR hub at `/api/qna/hubs/portal-notifications` |
| `VITE_MCP_URL` | MCP URL shown in the client configuration. Defaults to `http://localhost:5060/api/mcp`. Use HTTPS outside local development. |
| `VITE_PORTAL_SYSTEM_S3_URL` | Optional browser-facing S3 proxy base URL. For local subdomains use `https://dev.portal.querify.net/s3`. |
| `VITE_AUTH0_DOMAIN` | Auth0 domain |
| `VITE_AUTH0_AUDIENCE` | Auth0 API audience |
| `VITE_AUTH0_CLIENT_ID` | Portal SPA client id |
| `VITE_AUTH0_REDIRECT_URI` | optional Auth0 callback override |
| `VITE_AUTH0_LOGOUT_URI` | optional logout redirect override |

## Local setup

### 1. Install dependencies

```bash
cd apps/portal
npm ci
```

### 2. Create the environment file

```bash
cp .env.example .env
```

Set `VITE_AUTH0_CLIENT_ID` before expecting live sign-in to work.

### 3. Run the dev server

```bash
npm run dev
```

The Vite dev server runs on `http://localhost:5500`.

### 4. Polling fallback for Linux watcher limits

Enable polling only when native file watching fails, for example on Linux with `ENOSPC`.

```bash
CHOKIDAR_USEPOLLING=1 npm run dev
```

## Backend services required for realistic local testing

Start `Querify.Tenant.Portal.Api` for user, tenant, Planning and Integrations. QnA needs `Querify.QnA.Portal.Api` and its upload workflow needs `Querify.QnA.Worker.Api`. Start `Querify.Tenant.Worker.Api` for billing webhook processing or Planning email reminders. See [local development](../../backend/tools/local-development.md) for bootstrap and profile selection.

## Browser origins

In Development, both Portal APIs allow `http://localhost:5500`, `http://127.0.0.1:5500` and `https://dev.portal.querify.net`. To override these defaults, set `CORS__AllowedOrigins` on each Portal API to a semicolon-separated list of exact origins, without paths or trailing slashes. This setting is required outside Development. QnA uses the same list for SignalR WebSockets and credentialed negotiation requests. The public QnA API accepts noncredentialed browser requests from other origins and requires `X-Client-Key`.

## Provider callbacks

Use the same origin in the browser and the server's `Integrations:PortalOrigin`. Register `{origin}/app/integrations/gmail` in the Google web client. The optional local ChatGPT flow returns through `http://127.0.0.1:1456/auth/callback` to `{origin}/app/integrations/openai`. Start and finish sign-in in the same tab and workspace. Authorization responses are stripped before router initialization. The authenticated server owns the code exchange. Keep API keys and provider client secrets out of Vite variables.

## Portal SignalR notifications

The Portal uses `VITE_PORTAL_QNA_API_URL` plus `/api/qna/hubs/portal-notifications` for realtime
notifications.

Runtime expectations:

- The browser should create one SignalR connection for the authenticated Portal session.
- The hub subscribes the session to all workspaces allowed for the user. The connection URL omits `tenantId`.
- Switching workspace should not create repeated `/negotiate` requests and should not clear the
  notifications popup.
- The notifications popup lists realtime events received by this browser across the user's
  workspaces. Each item includes the workspace label.
- Opening a notification for a different workspace prompts for confirmation before the Portal
  changes the active workspace and follows the notification link.
- Source upload status is the first supported notification type, but the frontend presenter registry
  is structured for additional notification types.

## Auth0 local configuration

For `http://localhost:5500`, the Portal SPA client should allow:

- callback URL: `http://localhost:5500/login`
- logout URL: `http://localhost:5500/login`
- web origin: `http://localhost:5500`

If you use the local subdomain helper, also allow:

- callback URL: `https://dev.portal.querify.net/login`
- logout URL: `https://dev.portal.querify.net/login`
- web origin: `https://dev.portal.querify.net`

For refresh-token based SPA sessions, also configure:

- the Portal client as a Single Page Application with Refresh Token Rotation enabled
- the `https://querify.net` API audience with offline access enabled so Auth0 can issue refresh tokens for `offline_access`

### Required Post Login Action

Create a Post Login Action in Auth0 so the issued access token includes the user name, email and verification status needed by the Portal APIs. A new user requires a verified address at first sign-in.

1. Open the Auth0 Dashboard.
2. Go to **Actions** > **Library**.
3. Create a custom Action for the **Login / Post Login** trigger.
4. Paste this code:

```js
exports.onExecutePostLogin = async (event, api) => {
  const ns = 'https://querify.net/';
  if (event.user.name) {
    api.accessToken.setCustomClaim(`${ns}name`, event.user.name);
  }
  if (event.user.email) {
    api.accessToken.setCustomClaim(`${ns}email`, event.user.email);
    api.accessToken.setCustomClaim(`${ns}email_verified`, event.user.email_verified === true);
  }
};
```

5. Deploy the Action.
6. Go to **Actions** > **Flows** > **Login**.
7. Drag the Action into the **Post Login** flow and apply the flow changes.

Keep the custom-claim namespace aligned with the deployment. The backend accepts namespaced claims ending in `/name`, `/email` and `/email_verified`. The Portal frontend also reads `https://querify.net/name` and `https://querify.net/email` from access tokens.

Do not assume the Swagger UI client id used by backend APIs is also valid for the Portal app. The Portal needs its own SPA client configuration unless the same Auth0 application was explicitly set up for both use cases.

The `/logout` route starts logout. Auth0 redirects to `VITE_AUTH0_LOGOUT_URI` when set, otherwise it falls back to `{origin}{BASE_URL}login`. That final URL must be present in the Auth0 application's `Allowed Logout URLs`.

## Localization and direction

Portal language and direction now resolve in this order:

1. `User.Language` from the authenticated profile, when present
2. the locally stored Portal language in `localStorage`
3. browser language
4. English `en-US`

On unauthenticated routes such as `/login`, the frontend skips the profile step and resolves language from local storage first, then the browser language, then English.

User-facing language controls are available in:

- the login screen header
- profile settings
- the top toolbar beside notifications

For the full localization model, use [`../architecture/portal-localization.md`](../architecture/portal-localization.md).

## Containerized Portal

From the repository root, start only the Portal container with the SPA settings from the local environment file.

```sh
docker compose -f devops/local/docker/compose.yml --env-file apps/portal/.env up -d --build querify.portal.app
```

The browser accesses Vite on `http://localhost:5500` and the APIs on their published host ports. Rebuild the image after changing source files. For named HTTPS hosts and same-origin API requests follow the [local subdomain guide](local-subdomains.md). To run both frontend and backend in containers follow [local development](../../backend/tools/local-development.md).

## Useful validation commands

```bash
npm test
npm run build
npm run lint
npm run locales:check
```

The locale check validates keys and ICU placeholders against `en-US.json`. For the manual regression pass before merge, use [`../testing/validation-guide.md`](../testing/validation-guide.md).
