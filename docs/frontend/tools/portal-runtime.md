# Portal Runtime

## Purpose

Run `apps/portal` with Vite or as a local container. Use the same API origins and Auth0 client in either setup.

## Environment variables

Copy `apps/portal/.env.example` to `.env` and configure the Portal client values.

| Variable | Meaning |
|---|---|
| `VITE_PORTAL_TENANT_API_URL` | Tenant Portal API base URL |
| `VITE_PORTAL_QNA_API_URL` | QnA Portal API base URL. Also used for the Portal SignalR hub at `/api/qna/hubs/portal-notifications` |
| `VITE_MCP_URL` | Base MCP API URL and shared Auth0 audience. Defaults to `http://localhost:5060/api/mcp`. Use HTTPS outside loopback and omit any trailing slash. The Portal displays the workspace URL and the alternative header value. |
| `VITE_PORTAL_SYSTEM_S3_URL` | Optional browser-facing S3 proxy base URL. For local subdomains use `https://dev.portal.querify.net/s3`. |
| `VITE_AUTH0_DOMAIN` | Auth0 domain |
| `VITE_AUTH0_AUDIENCE` | Auth0 API audience |
| `VITE_AUTH0_CLIENT_ID` | Portal SPA client id |
| `VITE_AUTH0_REDIRECT_URI` | optional Auth0 callback override |
| `VITE_AUTH0_LOGOUT_URI` | optional logout redirect override |

Only the base URL is required to display the MCP address. The [operator setup](../../integrations/mcp-server.md#operator-setup) covers authentication and deferred enrollment of external apps. `VITE_AUTH0_CLIENT_ID` belongs to the Portal login. Keep secrets out of Vite.

## Local setup

### 1. Install dependencies

Use Node.js 22.12 or later in the 22.x line to match the container, or Node.js 24. Run `npm ci` after pulling dependency changes. The lockfile keeps React and React DOM on the same patch.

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

Keep the custom-claim namespace aligned with the deployment. The backend accepts namespaced claims ending in `/name`, `/email` and `/email_verified`. The Portal SPA reads the standard `sub`, `name` and `email` fields from the Auth0 SDK's `getUser()` result. It sends the access token to the APIs for server-side claim processing.

Do not assume the Swagger UI client id used by backend APIs is also valid for the Portal app. The Portal needs its own SPA client configuration unless the same Auth0 application was explicitly set up for both use cases.

The `/logout` route starts logout. Auth0 redirects to `VITE_AUTH0_LOGOUT_URI` when set, otherwise it falls back to `{origin}{BASE_URL}login`. That final URL must be present in the Auth0 application's `Allowed Logout URLs`.

## Production token and browser checks

The SPA requests `offline_access`. In [auth-provider.tsx](../../../apps/portal/src/platform/auth/auth-provider.tsx), `cacheLocation: "localstorage"` persists tokens, `useRefreshTokens` enables renewal and `useRefreshTokensFallback` permits silent authentication in an iframe. JavaScript running through an XSS vulnerability can read cached access and refresh tokens. A stolen Portal access token can be replayed with a different `X-Tenant-Id` for **every active membership** of that account, subject to the user's role. A stolen refresh token may extend access. Changing the workspace in the UI does not revoke tokens.

For each environment, record the following settings and the date of the check. Keep tokens and secrets out of the evidence.

- Verify [rotation and reuse detection](https://auth0.com/docs/secure/tokens/refresh-tokens/configure-refresh-token-rotation) on the Portal SPA. Keep the reuse interval (rotation overlap) at the shortest value that passes retry and concurrent-tab tests. Reuse detection is limited during that interval.
- Set finite [maximum (absolute) and idle refresh lifetimes](https://auth0.com/docs/secure/tokens/refresh-tokens/configure-refresh-token-expiration). Record both in seconds. The idle limit must be no longer than the maximum. Verify expiry and reauthentication with a test account in staging.
- Set a short [access token lifetime](https://auth0.com/docs/secure/tokens/access-tokens/update-access-token-lifetime) on the Portal API audience for Authorization Code with PKCE. Check `exp - iat` on a fresh access token locally. Test renewal across tabs and on reload, including browsers that restrict third-party cookies. A move to memory-only caching would need separate testing because silent authentication can fail in those browsers.

### Stage a Content Security Policy

The [Dockerfile](../../../apps/portal/Dockerfile) runs Vite for development. This repository does not configure the production Portal host. Set response headers on the HTTPS host serving the built HTML, including SPA fallback pages. Start with this [report-only policy](https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/Content-Security-Policy-Report-Only). Replace every placeholder before use.

```http
Reporting-Endpoints: portal-csp="https://REPORT_HOST/csp"
Content-Security-Policy-Report-Only: default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'self'; script-src 'self' 'sha256-y/XVGMVQkchkBbepN/K5OMl4LHYWNYvKRi6BMnHDUdk='; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; img-src 'self' data: blob:; connect-src 'self' https://TENANT_HOST https://QNA_HOST wss://QNA_HOST https://AUTH0_HOST https://UPLOAD_HOST; frame-src https://AUTH0_HOST; report-to portal-csp
```

- Use the exact hosts and non-default ports from `VITE_PORTAL_TENANT_API_URL` and `VITE_PORTAL_QNA_API_URL`. Resolve relative URLs against the Portal origin. QnA SignalR needs HTTPS negotiation and the explicit WebSocket origin. Use `VITE_AUTH0_DOMAIN` for both connections and the fallback iframe. The audience is an identifier.
- For uploads inspect the final browser PUT origin after [presigned URL rewriting](../../../apps/portal/src/platform/runtime/system-urls.ts). Use the public `VITE_PORTAL_SYSTEM_S3_URL` origin if configured, otherwise the signed URL's origin. Omit redundant HTTPS entries covered by `'self'`. Never put signed query strings in the policy.
- Google Fonts uses a stylesheet and a separate font host. Inline styles support the initial theme and dynamic UI styles. Keep inline **scripts** limited to the theme hash. Recompute it from the repository root after `npm --prefix apps/portal run build`. Check the delivered HTML too if the host transforms it. Include the script's whitespace and exclude the tags.

```bash
node --input-type=module <<'NODE'
import { readFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
for (const file of ['apps/portal/index.html', 'apps/portal/dist/index.html']) {
  const html = readFileSync(file, 'utf8').replace(/\r\n?/g, '\n');
  const scripts = [...html.matchAll(/<script>([\s\S]*?)<\/script>/g)];
  if (scripts.length !== 1) throw new Error('Review inline scripts in ' + file);
  console.log(file, 'sha256-' + createHash('sha256').update(scripts[0][1]).digest('base64'));
}
NODE
```

1. Point `REPORT_HOST` and the path at an approved collector. Restrict access, strip sensitive URL data and verify delivery with a controlled staging violation. Inspect the actual document response headers and browser console.
2. Test sign-in, callbacks, renewal and logout, workspace switching, both APIs, SignalR reconnect, uploads, fonts, theme and notifications. Check the QnA external source inspector with a disallowed origin. Its browser HEAD/GET can be blocked and should fall back to the API. Avoid a blanket HTTPS allowance.
3. Investigate violations, narrow exceptions to confirmed origins, then canary the reviewed policy as `Content-Security-Policy`. Keep reporting enabled and revert to report-only on authentication or feature regressions.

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
