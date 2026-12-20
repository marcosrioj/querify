# Querify Portal App

## Purpose

This document is the main frontend guide for `apps/portal`. It covers scope, tech stack, backend contracts, architecture rules, and Portal-specific conventions. For shared UI patterns and page composition rules, use [`portal-app-ui-prompt-guidance.md`](portal-app-ui-prompt-guidance.md). For Getting Started, setup progress, empty states, and recommended-next-action logic, use [`portal-getting-started-guidance.md`](portal-getting-started-guidance.md).

## Scope

`apps/portal` is the tenant-facing web application for Querify. It is responsible for:

- authenticated workspace access
- Tenant workspace context, settings, member, profile, and billing flows
- QnA management screens for spaces, questions, answers, sources, tags, and activity
- Planning tasks, lists, calendar events and activity
- Integrations for Gmail, OpenAI and MCP clients
- frontend-owned localization and direction handling

It is not the BackOffice UI and it does not own BackOffice API concerns.

## Technology stack

- React and React DOM 19.3 with matching TypeScript declarations
- Vite
- Tailwind CSS v4
- TanStack Query and shared responsive list controls
- Auth0 SPA authentication with `@auth0/auth0-spa-js`
- `react-hook-form` plus Zod 4 for forms and validation
- `lucide-react` for icons
- `sonner` for toast notifications
- Portal locale catalogs, `Intl` and Temporal for presentation and date handling
- `@microsoft/signalr` 11 for Portal realtime notifications from backend hubs

## Typography

Host Grotesk is the Portal's product typeface. It is loaded once in `apps/portal/index.html` from
Google Fonts with weights `300..800`, exposed through `--portal-font-sans`, and mapped into
Tailwind's `--font-sans` and `--default-font-family` tokens in `src/css/config.reui.css`.

Implementation rules:

- do not reintroduce Inter, Arial, Helvetica, or ad hoc `system-ui` stacks in product UI
- use the shared CSS variable or Tailwind font tokens instead of per-component font-family rules
- use Lucide icons for actions and context hints
- keep `font-mono` only for code, keyboard shortcuts, generated ids, JSON, logs, and other values
  where monospace carries semantic scanning value

## Repository structure

```text
apps/portal/
  src/
    app/           # bootstrap, router, layouts
    domains/       # feature domains (QnA, Planning, integrations, settings, billing, members, auth, tenants)
    platform/      # auth, runtime, API client, telemetry, tenant context
    providers/     # React providers (QueryClient, toast, theme)
    shared/
      ui/          # reusable components (tables, forms, placeholders, badges)
      layout/      # page layout primitives, shells, navigation
      lib/         # utilities, i18n, language config
      realtime/    # SignalR Portal notification client/provider/hooks
      constants/   # backend enum UI metadata
      types/       # shared TypeScript types
    components/    # UI component implementations
    css/           # global styles, Tailwind extensions
```

Reuse the existing structure instead of creating page-specific islands.

## Backend integrations

The Portal currently integrates with:

- `Querify.Tenant.Portal.Api`
- `Querify.QnA.Portal.Api`


Operational constraints reflected in the frontend:

- Auth0 supplies the authenticated subject. The Portal requests tokens through the SDK for API calls and SignalR. It rejects a changed subject before sending any request created by the previous account.
- A new subject receives an independent QueryClient, inbox and workspace selection. Only an internal `/app/` route is accepted as a login return path.
- The user profile resolves before workspace discovery. First sign-in requires a verified email. A failed identity or membership lookup blocks protected routes and offers retry and sign-out.
- The switcher uses active memberships from `GET /api/tenant/tenants/get-all`. It checks membership again when switching. A workspace selection is a preference scoped to the account and never grants access.
- Workspace summaries contain identity, edition, activity and `currentUserRole`. The owner can edit the workspace and edition, read or regenerate its public key, manage members and view billing. Members can read the workspace and its member list. The API enforces these permissions.
- Both Portal APIs require a workspace by default. Pass the selected ID through `portalRequest({ tenantId })` for QnA, Planning, Integrations, billing, members, client keys and workspace settings. The API checks active membership on every request. Only `X-Tenant-Id` selects the workspace. Keep `tenantId` out of query strings and request bodies.
- Authenticated users can read and update their profile, list their workspaces and create a workspace without a workspace header. Both Portal APIs accept authenticated `GET /version` without this header. The endpoint returns 404 when the deployment has no `build_info.json`.
- At `/app/settings/tenant`, accounts with no active workspace start in creation mode. Existing members and owners can choose **Create workspace**. Creation sends only `name` and `edition` to `POST /api/tenant/tenants/create`. The API makes the caller the owner and returns the new ID with HTTP 201. The Portal refreshes memberships and selects the new ID only after verifying access.
- Workspace names in the Portal accept 2 to 128 characters. Canceling creation restores any unsaved edits to the current workspace.
- **Save workspace** updates the selected workspace through `POST /api/tenant/tenants/update`. Only owners can submit this form. The body contains `name` and `edition` and the workspace ID stays in `X-Tenant-Id`.
- The Portal remounts workspace views when the selected workspace or role changes, clearing drafts and pending confirmations. Switching from the sidebar opens the dashboard. Confirmed notification links open the requested resource.
- SignalR uses `/api/qna/hubs/portal-notifications` on the QnA Portal API with no workspace query parameter.
- Tenant and QnA pagination uses `SkipCount`, `MaxResultCount`, and `Sorting`. Planning uses a one-based `page` and `pageSize`
- `ApiErrorException` produces PascalCase fields `{ ErrorCode, MessageError, Data }`. `Data` is null or a JSON-encoded string. The Portal also accepts camelCase fields for compatibility.
- Portal UI translation is frontend-owned; backend DTOs do not provide translated labels
- SignalR notifications are UX acceleration only. Domain pages must still load authoritative state
  through normal API queries on page load and refresh.

API errors shown in toasts, confirmation failures, or page placeholders must go through `src/platform/api/api-error.ts`. That module normalizes `MessageError`, maps dynamic backend messages to stable frontend messages, and sends the result through the Portal i18n catalogs. Do not render raw backend error strings directly in components.

## Shell and navigation architecture

- Keep the tenant/workspace switcher in the sidebar header. Do not move it to the top toolbar.
- Keep primary navigation grouped by user tasks: Modules, Administration, and Account.
- Under Modules, identify QnA as **Base** with the knowledge-base icon and description. Base is the primary knowledge module, not a generic dashboard group.
- Keep Planning and Integrations as sibling module parents. Preserve the existing MCP route under Integrations.
- Build navigation, login module descriptions and quick links from `src/shared/constants/navigation.tsx`. Hide owner-only links for members.
- The top toolbar contains breadcrumbs, command search, notifications and the user menu. The language selector sits in the sidebar footer.
- Render page location as one toolbar trail: parent navigation links plus the current page title. Page headers register the current title, back target, and hint text instead of rendering a second competing title in the page body.
- Toolbar breadcrumb labels must truncate on one line using `min-w-0`; do not wrap or force page overflow.
- In-screen relationship navigation is not a replacement for module navigation. Use it only inside a domain screen for child and relationship management.
- Breadcrumbs for QnA child records must show the full ownership line (e.g., Space → Question → Activity). Only the Space detail page itself should show the Space name.
- The fixed sidebar is a desktop-only pattern. Below the `xl` breakpoint, use the mobile/tablet header and drawer.
- Keep the JavaScript shell breakpoint in `useIsMobile` aligned with the Tailwind breakpoint used by the sidebar and mobile header. Do not let React render one shell mode while CSS displays another.
- The Portal must work down to a 320 CSS pixel viewport. Root, shell, and page flex containers must allow shrinking with `min-w-0`.

## Formatted content

Use the [shared reader](formatted-text.md) in the detail view and a controlled preview in the editor. Planning details use `useModuleWrite` for an editable occurrence's description. QnA details use [RecordText](../../../apps/portal/src/domains/qna/record-text.tsx) for summaries, answer bodies and context notes. Each write targets one [Portal text field](../../backend/architecture/dotnet-backend-overview.md#portal-text-edits). Refresh the affected workspace queries on settlement. Keep source metadata and read-only records free of write callbacks.

## Planning and Integrations

The Tenant Portal host serves both modules at `/api/planning` and `/api/integrations`. Their request hooks use the Auth0 session and selected workspace ID. Query keys include the module, workspace and user. A changed workspace or account remounts the feature subtree and drops any open forms and selections.

- `/app/planning/today` groups tasks by the earlier scheduled date or deadline. Quick capture here schedules for today. Inbox and Tasks create undated tasks. The agenda uses the user profile time zone, defaulting to UTC.
- `/app/planning/inbox` uses the built-in inbox. `/app/planning/tasks` supports lists, search, date ranges, completion filters and sorting. Select up to 25 visible tasks to review a batch. The client sends versioned changes in order and stops on the first error. Refresh the results before retrying.
- `/app/planning/events` shows a day, Monday-based week, 30 days or upcoming events. Busy overlaps are calculated before filtering. Agenda copy includes the selected times, titles and display time zone. The last all-day date shown in the editor is inclusive. The wire format uses an exclusive end date.
- A task or event opens its own history and editor. Blocking time drafts an independent event. Repetition is defined at creation. Later edits, completion, deferral and deletion target one occurrence. A task with a known next date can verify that date before completing the current one. A stale revision must be reloaded.
- Explicit pop-up reminders appear in any authenticated Portal view while the relevant workspace is open. The Portal asks for events with custom reminders at sign-in, after a local event change, on workspace or time-zone changes and at local midnight. It sets a timer for the next alert. The tab can be suspended by the browser, so delivery may wait until it resumes. Leaving the workspace closes its alerts. All-day notices count back from midnight in the event's time zone.
- `/app/planning/activity` searches interaction details and filters by source, action and status. **Changes only** shows deleted records and field comparisons. **Notes** groups the original interaction and its replies. Ctrl+K or Cmd+K opens the Portal launcher and searches task records and events in the next 30 days.
- `/app/integrations/gmail` lets each user configure a Google OAuth client and optional Tenant Public API URL for the selected workspace. It shows separate copyable URLs for the OAuth redirect and the user’s Pub/Sub destination. The status query refreshes for up to 45 seconds after a delivery test. Sorting uses the selected OpenAI provider. See the [setup and troubleshooting guide](../../integrations/gmail-openai.md#connect-gmail).
- `/app/integrations/openai` keeps separate ChatGPT and Platform credentials. Only **Activate** selects the provider for the current user and workspace. The ChatGPT login needs a local loopback host. Copying requires confirmation on the chosen card and sends the source workspace ID and provider. The server checks membership and handles credentials.
- `/app/mcp` displays the active workspace URL, the shared base address and the corresponding `X-Tenant-Id` value. It derives these locally from `VITE_MCP_URL` and the selected workspace. The optional scope list starts with read access and resets on workspace change. The external app handles sign-in. See the [MCP guide](../../integrations/mcp-server.md).

## Realtime Notifications

The Portal notification layer is user-global, not scoped to the currently selected workspace.

- `PortalNotificationsProvider` opens one SignalR connection per authenticated Portal session.
  Tenant switching must not recreate the connection or clear the notification inbox.
- The hub authenticates the user and delivers notifications for active memberships through the user group. The browser filters incoming messages and the visible inbox against active workspace summaries.
- The inbox is an in-memory browser inbox for the authenticated user. It is cleared on logout or
  user change, not on workspace change. It is not a durable notification store.
- Every notification item must identify the notification's `tenantId` using the user's known
  workspace summaries. If the workspace cannot be resolved locally, show a safe fallback such as
  `Unknown workspace`.
- Notification list rows should stay concise: title, status/resource metadata, workspace, and time.
  Do not render payload descriptions in the list by default.
- Presentation is centralized in `shared/realtime/portal-notification-presenters.ts`. Source upload
  status is only the first presenter; new notification types should add presenters instead of
  special-casing the shell menu.
- Domain-specific realtime handlers may update tenant-scoped query caches only after checking that
  `notification.tenantId === currentTenantId`. The global inbox should still record notifications
  from every allowed workspace.
- Clicking a notification for the current workspace marks it read and navigates normally. Clicking a
  notification for another workspace must ask for confirmation before changing workspace. On
  confirmation, check the current membership list, set the notification workspace as current, then
  navigate to the notification target. If the workspace is no longer available to the user, show an
  error and do not navigate.
- Any new notification UI strings must be added to every file in
  `apps/portal/src/shared/lib/i18n/locales/*.json`.

## Fast Refresh-safe exports

Keep React component modules in `apps/portal/src/**/*.tsx` compatible with Vite Fast Refresh:

- A component file should export React components and TypeScript types only.
- Move shared `cva(...)` helpers to sibling modules such as `button.variants.ts` or `input.variants.ts`.
- Move shared hooks, contexts, constants, and non-JSX helpers to sibling `*.ts` files.
- Do not export runtime helpers like `buttonVariants`, `useDataGrid`, `useFormField`, `dateInputStyles`, or component-local constants from the same `.tsx` file that exports components.

Preferred pattern:

```text
components/ui/button.tsx
components/ui/button.variants.ts
components/ui/input.tsx
components/ui/input.variants.ts
```

## Localization and direction

Portal language and direction resolve in this order:

1. `User.Language` from the authenticated profile, when present
2. the locally stored Portal language in `localStorage`
3. browser language
4. English `en-US`

On unauthenticated routes such as `/login`, the frontend skips the profile step and resolves from local storage, then browser language, then English.

Direction (`ltr` or `rtl`) is applied at the document level by the frontend.

Implementation references:

- [`portal-localization.md`](portal-localization.md)
- `apps/portal/src/shared/lib/language.ts`
- `apps/portal/src/shared/lib/i18n/locales/*.json`

## Date and time rendering

The Portal treats backend timestamps as UTC instants. Backend DTO fields that end in `Utc` must be
rendered through `apps/portal/src/shared/lib/time-zone.ts` or an equivalent formatter that passes an
explicit `timeZone` option to `Intl.DateTimeFormat`.

Timezone resolution for authenticated Portal screens is:

1. `User.TimeZone` from the Tenant Portal profile endpoint, when present and supported by the browser
2. `UTC`

The browser timezone is available as a selectable IANA timezone value in the profile picker, but it
is not an implicit display fallback. Do not rely on `Intl.DateTimeFormat(...)`, `toLocaleString(...)`,
`toLocaleDateString(...)`, or `toLocaleTimeString(...)` without an explicit `timeZone` for user-facing
timestamps, because that silently applies the browser's local timezone. Sorting and comparisons may
use `new Date(value).getTime()` because those operations compare instants rather than render local
time.

## Implementation rules

For shared components, layout standards, form rules, relationship sections, action patterns, visual hierarchy, responsive behavior, state handling, and domain-specific UI patterns, use [`portal-app-ui-prompt-guidance.md`](portal-app-ui-prompt-guidance.md).

For the Portal's Getting Started sequence, setup-progress completion criteria, empty-state inventory, page hints, and recommended-next-action behavior, use [`portal-getting-started-guidance.md`](portal-getting-started-guidance.md).

## Current implementation notes

- Owners add members by name and email. The API assigns the member role and links a new account only after its email is verified.
- Billing is backed by the Tenant Portal billing summary, subscription, invoice, and payment endpoints.
- Some QnA filtering remains constrained by backend list contracts and should stay page-scoped where the API surface is intentionally narrow.
- Planning and Integrations pages use the selected `Tenant.Id` directly and show the standard workspace-required state only when no tenant is selected.

## Local runtime and operating workflow

Use [`../../execution-guide.md`](../../execution-guide.md) first when you need to decide whether the task is frontend-only, backend-only, or cross-boundary.

For environment variables, Auth0 setup, `npm ci`, `npm run dev`, and build or lint commands, use [`../tools/portal-runtime.md`](../tools/portal-runtime.md).

For browser-facing local hostnames such as `dev.portal.querify.net`, use [`../tools/local-subdomains.md`](../tools/local-subdomains.md).

For the required frontend validation pass before merge, use [`../testing/validation-guide.md`](../testing/validation-guide.md).
