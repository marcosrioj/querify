# Frontend Validation Guide

## Purpose

This document defines how the Portal frontend is currently validated and what must be checked before merging frontend changes.

## Current state

The Node test runner exercises Planning date handling, recurrence payloads, conflicts, explicit reminders, activity comparisons, provider callback isolation, workspace selection, role-based navigation, login return paths and upload notification payloads using synthetic data. `tests/portal-api.test.ts` checks workspace headers, request bodies and localized 403 feedback with a simulated HTTP response. It also checks numeric form inputs, including conversion of sort text to nonnegative integers for questions and answers. The production build first type-checks the application project with `npm run typecheck`. Use browser checks for navigation, visual layout and provider interactions.

## Required validation commands

```bash
cd apps/portal
npm ci
npm run locales:check
npm run lint
npm test
npm run build
```

Use `npm run dev` for the browser verification pass. Set `CHOKIDAR_USEPOLLING=1` only on hosts that need polling.

## Formatted content

From `apps/portal`, run `npx playwright install chromium` once if the matching browser is missing, then `npm run test:reader-browser`. The test fixture starts a loopback Vite server without environment files. It mounts the shared reader, dashboard, workspace settings, Planning and QnA pages with synthetic authentication and intercepted HTTP calls. The suite covers workspace creation and selection, legacy origin channels, accepted answer eligibility, dashboard coverage and optional Space slugs. No user account, public callback, AI service or database is needed. Generated screenshots go to `output/playwright/results` at the repository root.

- `npm test` covers detection, safety budgets, exact JSON lexemes, source mapping for duplicate and nested list items, tabular edits, link validation and rendered components. The [reader design](../architecture/formatted-text.md) documents the fallback rules.
- The browser suite checks both themes, keyboard controls, headings, editable and disabled checkboxes, right-to-left UI, local table scrolling and widths from 320 to 1,440 pixels. It checks the clipboard argument before OS newline conversion and simulates a denied clipboard.
- In record details, toggle a checkbox with Space, reorder siblings, change a date and a labelled value, then undo. Verify one PATCH per edit with the correct workspace and the latest etag or original text. Confirm a conflicting change refreshes the record without replay and that a denied write leaves the source intact. Check the same ID in another workspace for stale text and undo controls.
- Filter and sort a Markdown table with repeated checkbox labels. Verify that these view changes send no writes. Click a box and use Space on another row. Check the original row and column after each edit, the active filter and sort, and exact restoration with Undo. Confirm disabled boxes on read-only records and draft-only changes in the preview.
- Clear the filter and choose **Save order** to persist the sort. Edit a cell, add a row, cancel deletion, then confirm it. In a JSON table, verify filtering and sorting across pages without changing the original.
- In a create or edit form, change the checklist through the preview. Confirm the textarea reflects the new draft, Undo restores the source and no request is sent until the form is saved. Check Enter in a table filter, and verify that no image, embed or link loads automatically.
- Run `dotnet test dotnet/Querify.Mcp.Test.IntegrationTests` from the repository root for discovery by scope, server instructions, original content, versions and isolation.

### Synthetic screenshots

Compare a [desktop task](formatted-text/task.png), [mobile event](formatted-text/event.png), [desktop question](formatted-text/question.png) and [mobile answer](formatted-text/answer.png). The [JSON table](formatted-text/json-mobile.png) shows a Portuguese mobile interface and the [RTL example](formatted-text/rtl.png) shows an Arabic interface with an English record. These screenshots contain only test data.

## Manual regression matrix

### Auth and session changes

Verify:

- login redirect succeeds
- logout returns to the expected route
- protected routes behave correctly when unauthenticated
- authenticated routes render with the correct tenant context
- a first sign-in with an unverified or conflicting email shows a localized explanation and keeps protected screens closed
- switch accounts and verify the workspace preference, cached data and inbox are isolated
- deliver a source notification for another active workspace and verify the navigation confirmation, unchanged hub connection and cache isolation. Inactive workspaces must not appear

### Workspace access

Use disposable workspaces A and B with distinct members, keys and billing data. Follow [Portal runtime](../tools/portal-runtime.md) to sign in with a test account that owns A and is a member of B.

- In the browser network panel, verify that loading and saving the profile and listing workspaces omit `X-Tenant-Id`. The switcher lists only active memberships. Authenticated `GET /version` on either Portal API also omits the header. Expect 404 if `build_info.json` is absent.
- In `/app/settings/tenant`, create a first workspace with a test account. Then try **Create workspace** as a member of an existing workspace. Cancel once and confirm the original details remain. Submit and verify `POST /api/tenant/tenants/create` sends only `name` and `edition` without `X-Tenant-Id`. Verify the Portal refreshes active memberships and selects the returned ID with owner permissions.
- In A, add and remove a test member, rotate the test client key, review billing and save workspace settings. Each request must send exactly one `X-Tenant-Id` for A and omit `tenantId` from the URL and body. Verify the invitation sends only `name` and `email`, and the settings update sends only `name` and `edition`.
- Switch to B. Confirm its data is unchanged, both roles can list members and only owners can manage members, edit settings or request client keys and billing.
- With the switcher open in A, have B’s owner revoke the test account’s membership. Selecting B must fail. A request from a tab still using B must return 403 and display the localized equivalent of “You do not have access to this workspace.”
- Compare a missing record with a reference to a record in another workspace. Both should show the same missing-record feedback without workspace IDs.

### Planning and integration changes

- Create a dated task from Today and an undated one from Inbox, then confirm the deadline can precede the scheduled date. Verify a single occurrence change and a cancelled batch.
- Edit a timed event around a daylight saving change. Verify the displayed zone and inclusive last date for all-day entries. Check that copied agendas omit descriptions and locations.
- Set an explicit pop-up, open a QnA page in the same workspace and confirm a single notice links to the correct event. Check dismissal, completed events, a workspace change and an all-day event around a daylight saving change.
- Filter the activity log to changes. Review a multiline edit, open the notes thread, add a reply and verify the original interaction remains visible.
- Change workspace with an unsaved editor and with a confirmation open. Check that no draft, current selection or cached results leak between users or workspaces.
- Check the Gmail and OpenAI consent return, invalid callback, workspace copy confirmation and disabled watch actions. Use synthetic accounts. Do not send messages to real recipients.
- In Gmail, check the redirect URI and save a Google client with and without a public API URL. Confirm the saved secret never returns in status. Switch workspaces with an unsaved edit and switch users in the same workspace. Check that values stay private and that each push URL contains the correct tenant ID and a distinct profile ID. Try changing the URL, disconnecting and removing settings. Follow the [Gmail guide](../../integrations/gmail-openai.md#connect-gmail) to verify the expected effects.
- Open `/app/mcp` with only the base MCP URL configured. The workspace URL should be immediately copyable. Verify that there is no application selector, generated configuration file, callback or OAuth credential on the page.
- Create another workspace and open the page in both. Compare the copied URL with `VITE_MCP_URL/w/{workspaceId}`. Under **Workspace header**, confirm that the base URL is constant and the separate `X-Tenant-Id` value follows the selected workspace. Test missing or malformed values and check that nothing sensitive is reflected.
- Check that the optional scope list starts read-only, disables copying an empty selection and resets when switching workspaces. Verify that scope changes leave the URL intact. Check mobile widths and RTL. Complete the [staging login check](../../integrations/mcp-server.md#verify-access) after the operator configures OAuth.

### Domain data-flow changes

Verify:

- list pages show loading, empty, success, and error states correctly
- detail pages load the expected record and related sections
- mutations revalidate the affected data
- API failures surface user-facing feedback instead of silent breakage

### Destructive or long-running actions

Verify:

- `ConfirmAction` appears where required
- pending state is visible
- success and error feedback are explicit
- irreversible actions are not triggered accidentally

### Localization changes

Verify:

- the new key exists in `en-US`
- all locale files remain aligned
- language resolution still works on authenticated and unauthenticated routes
- `lang` and `dir` update correctly for RTL and LTR locales

### Layout and shared UI changes

Verify:

- the page still uses the intended shared layout
- responsive behavior works on narrow and wide viewports
- no affected route creates horizontal page overflow at 320, 360, 375, 414, 768, 1024, 1279, 1280, and desktop widths
- tablet widths below `xl` use the header and drawer shell, not the fixed desktop sidebar
- list pages use stacked card rows below `xl` and table layout from `xl` upward unless the page intentionally owns a different responsive pattern
- root, shell, page, cards, filters, tables, dialogs, sheets, popovers, and flex children can shrink with `min-w-0` or equivalent constraints
- long unbroken content such as URLs, external ids, checksums, user agents, and generated tokens wraps inside cards and cells
- skeletons, empty states, and error states still fit the surrounding layout
- focus flow and keyboard activation remain intact for dialogs, buttons, and confirms
- light and dark themes both use readable contrast and token-based surfaces
- product UI text uses Host Grotesk through the global Portal font tokens; no affected component
  reintroduces Inter or a hardcoded alternate sans-serif stack
- `ActionPanel` and `ActionButton` surfaces keep the square, lightly rounded action identity
- detail-page action bars keep regular actions on the left, destructive actions grouped on the right, and `Delete` as the final content-width action
- detail-page right rails use one consolidated overview card for status, metrics, workflow, settings, and metadata instead of stacked summary cards
- enum values inside detail overview cards render with the established badge/status components
- `RecommendedNextActionCard` still owns its own action button instead of being merged into the detail action bar
- relationship sections behave as local tabs, not anchors or global-list redirects
- child lists with more than five items offer 5, 10 and 20 items per page. Check parent scope and server paging on relationship queries, and local paging on embedded Source links
- API-backed relationship selects use `SearchSelect` or `SearchSelectField`
- editable fields have both a clear label and field-level explanation through `description`, `hint`, or a visible label paired with `ContextHint`

### Responsive list regression check

Run this check whenever a change touches the Portal shell, `ListLayout`, `DataTable`, `Card`, `SearchSelect`, pagination, top-level list pages, or shared filter/action surfaces.

Required routes:

- `/app/spaces`
- `/app/sources`
- `/app/tags`
- `/app/planning/today`, `/app/planning/tasks`, `/app/planning/events` and `/app/planning/activity`
- `/app/integrations/gmail`, `/app/integrations/openai` and `/app/mcp`

Required viewport widths:

- `320`
- `360`
- `375`
- `414`
- `768`
- `1024`
- `1279`
- `1280`
- at least one wider desktop size, such as `1440`

For each route and width:

- verify `document.documentElement.scrollWidth` and `document.body.scrollWidth` do not exceed the viewport, except for an explicitly local scroll container
- verify visible elements do not extend beyond the viewport bounds
- verify the mobile/tablet shell is active below `1280px`
- verify the desktop sidebar is active at `1280px` and wider
- on tabular routes such as Spaces, Sources and Tags, verify the table appears at `1280px` and stacked cards appear below that width
- for Planning, Integrations and MCP, check each route's own rows, cards, forms and controls at every width
- use representative data with long unbroken strings so URLs, ids, checksums, and user agents cannot hide wrapping defects

## Change-driven checklists

### If you changed a domain page

- the domain route renders
- data loads through the expected hook or API path
- empty and error states are explicit
- navigation back to list and detail flows still works
- relationship tabs stay scoped to the current record
- destructive actions require confirmation
- right-rail actions, metadata, workflow rules, and timing summaries remain readable in dark mode
- top-level list pages were checked across the responsive list regression matrix when their list, filters, toolbar, pagination, or row content changed

### If you changed shared UI primitives

- at least one representative consumer page was manually checked
- no layout regression was introduced in list, detail, and settings contexts
- lint and build still pass
- light and dark theme behavior was checked on every affected primitive
- responsive list consumers were checked at mobile, tablet, and desktop widths when the primitive affects width, wrapping, popovers, tables, cards, dialogs, sheets, filters, or actions

### If you changed localization logic

- login flow respects the unauthenticated resolution order
- authenticated flow respects profile language when present. Clearing it retains the device preference, followed by the browser language and English as fallbacks
- sidebar footer and profile selectors still update language consistently

## When to add automation

Automation should be introduced only when a repeated regression pattern justifies it.

Good candidates:

- auth redirects and protected route handling
- localization and direction switching
- critical list, detail, and mutation flows

Until then, treat the manual checklist as required engineering work, not as optional polish.

## Frontend validation checklist

- `npm run lint` passes
- `npm run build` passes
- affected browser flows were exercised manually
- affected shell, list, shared UI, and filter changes were checked against the responsive list regression matrix
- loading, empty, error, and confirmation states were checked
- localization was checked when user-facing copy changed
- documentation was updated if the runtime or validation workflow changed

## Related documents

- [`../architecture/portal-app.md`](../architecture/portal-app.md)
- [`../tools/portal-runtime.md`](../tools/portal-runtime.md)
- [`../../backend/testing/integration-testing-strategy.md`](../../backend/testing/integration-testing-strategy.md)
