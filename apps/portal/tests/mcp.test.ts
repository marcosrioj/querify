import test, { type TestContext } from "node:test";
import { createElement as element } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router-dom";
import assert from "node:assert/strict";
import { fileURLToPath } from "node:url";
import { createServer } from "vite";
import { workspaceConnection } from "../src/domains/mcp/workspace-connection";

const audience = "https://mcp.example.org/api/mcp";
const first = "536bafce-5d87-4246-a9bb-233218955501";
const second = "0f5712dd-11a1-477c-a9c9-bbc27cdab591";

test("Workspace selection changes both the URL and header ID while preserving the base audience", () => {
  for (const workspace of [first, second]) {
    const connection = workspaceConnection(audience, workspace.toUpperCase());
    assert.deepEqual(connection, {
      audience,
      workspaceId: workspace,
      workspaceUrl: audience + "/w/" + workspace,
    });
    assert.deepEqual(connection, workspaceConnection(audience, workspace));
  }
});

test("Only the public MCP path or loopback and a valid workspace may reach the clipboard", () => {
  for (const base of [
    "http://localhost:5060",
    "http://127.0.0.1",
    "http://[::1]:5060",
  ]) {
    assert.ok(workspaceConnection(base + "/api/mcp", first));
  }
  for (const url of [
    "bad input",
    "http://example.org/api/mcp",
    "http://127.0.0.1.example.org/api/mcp",
    "https://user:password@example.org/api/mcp",
    "https://bad'host/api/mcp",
    audience + "?token=hidden",
    audience + "#fragment",
    audience + "/",
    audience + "/w/" + first,
    audience + "\n",
  ]) {
    assert.equal(workspaceConnection(url, first), null);
  }
  for (const id of [
    "",
    "not-an-id",
    first + "/../x",
    "00000000-0000-0000-0000-000000000000",
    first + "\n",
  ]) {
    assert.equal(workspaceConnection(audience, id), null);
  }
});

async function loadPortal(t: TestContext, url = audience) {
  const vite = await createServer({
    root: fileURLToPath(new URL("..", import.meta.url)),
    envFile: false,
    server: { middlewareMode: true, ws: false, watch: null },
    optimizeDeps: { noDiscovery: true },
    define: {
      "import.meta.env.VITE_AUTH0_CLIENT_ID": JSON.stringify("PortalSpa"),
      "import.meta.env.VITE_MCP_URL": JSON.stringify(url),
    },
  });
  t.after(() => vite.close());
  return vite;
}

async function renderSetup(t: TestContext, workspace: string, url = audience) {
  const vite = await loadPortal(t, url);
  const { McpPage } = await vite.ssrLoadModule("/src/domains/mcp/mcp-page.tsx");
  const { TenantContext } = await vite.ssrLoadModule(
    "/src/platform/tenant/tenant-context.ts",
  );
  const { AuthContext } = await vite.ssrLoadModule(
    "/src/platform/auth/auth-context.ts",
  );
  const { QueryProvider } = await vite.ssrLoadModule(
    "/src/providers/query-provider.tsx",
  );
  const { PortalI18nContext } = await vite.ssrLoadModule(
    "/src/shared/lib/portal-i18n-context.ts",
  );
  const { PageChromeContext } = await vite.ssrLoadModule(
    "/src/shared/layout/page-chrome-context.ts",
  );
  const currentTenant = { id: workspace, name: "New team" };
  const settings = {
    currentTenant,
    currentTenantId: workspace,
    tenants: [currentTenant],
  };
  const page = element(
    TenantContext.Provider,
    { value: settings },
    element(McpPage),
  );
  const contexts = element(
    AuthContext.Provider,
    { value: { status: "anonymous" } },
    element(
      PortalI18nContext.Provider,
      { value: { t: (key: string) => key, direction: "ltr" } },
      element(
        PageChromeContext.Provider,
        { value: { chrome: {}, setChrome: () => {} } },
        page,
      ),
    ),
  );
  return renderToStaticMarkup(
    element(MemoryRouter, null, element(QueryProvider, null, contexts)),
  );
}

test("The Portal uses a single MCP base URL independently of the Portal SPA identity", async (t) => {
  const vite = await loadPortal(t);
  const { RuntimeEnv } = await vite.ssrLoadModule(
    "/src/platform/runtime/env.ts",
  );
  assert.equal(RuntimeEnv.auth0ClientId, "PortalSpa");
  assert.equal(RuntimeEnv.mcpUrl, audience);
  assert.deepEqual(
    Object.keys(RuntimeEnv).filter((key) => key.startsWith("mcp")),
    ["mcpUrl"],
  );
});

test("The workspace URL is immediately available without choosing or configuring an app", async (t) => {
  const html = await renderSetup(t, first);
  assert.match(html, /New team/);
  assert.match(html, /Copy workspace URL/);
  assert.match(html, /Sign in to Querify/);
  assert.ok(html.includes(audience + "/w/" + first));
  assert.ok(html.indexOf(audience + "/w/" + first) < html.indexOf("<details"));
  assert.doesNotMatch(
    html,
    /<pre|combobox|PortalSpa|client[_-]?id|client[_-]?secret|callback|bearer|access[_-]?token/i,
  );
});

test("The alternative uses the base address and the active workspace ID as a separate header", async (t) => {
  const html = await renderSetup(t, second);
  assert.ok(html.includes(audience + "/w/" + second));
  assert.ok(!html.includes(first));
  assert.ok(html.includes(">" + audience + "<"));
  assert.match(html, /X-Tenant-Id/);
  assert.ok(html.includes(">" + second + "<"));
  assert.match(html, /Copy workspace ID/);
  assert.match(html, /Copy server URL/);
});

test("Permission hints start with read access and copying scopes is independent of the URL", async (t) => {
  const html = await renderSetup(t, first);
  assert.match(html, /Copy scopes/);
  const checked = [...html.matchAll(/<label\b[^>]*>(.*?)<\/label>/gs)]
    .map(([, label]) => label)
    .filter((label) => label.includes('aria-checked="true"'))
    .map((label) => label.replace(/<[^>]*>/g, "").trim());
  assert.deepEqual(checked, ["knowledge:read", "planning:read"]);
  assert.ok(!html.includes(first + "?"));
});

test("A malformed endpoint or workspace exposes no connection details", async (t) => {
  for (const [workspace, url] of [
    ["invalid", audience],
    [first, audience + "?token=hidden"],
  ]) {
    const html = await renderSetup(t, workspace, url);
    assert.match(html, /MCP is unavailable/);
    assert.doesNotMatch(
      html,
      /Copy workspace URL|Copy server URL|hidden-token|token=hidden|X-Tenant-Id/,
    );
  }
});
