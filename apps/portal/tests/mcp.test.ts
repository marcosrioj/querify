import test from "node:test";
import assert from "node:assert/strict";
import { clientConfig, type McpClient } from "../src/domains/mcp/client-config";

const audience = "https://mcp.example.org/api/mcp";
const first = "536bafce-5d87-4246-a9bb-233218955501";
const second = "0f5712dd-11a1-477c-a9c9-bbc27cdab591";
const scopes = ["planning:read", "tenant:read"];

function config(client: McpClient, workspace = first, header = false) {
  const result = clientConfig(audience, workspace, client, header, scopes);
  assert.ok(result);
  return result;
}

test("Generic JSON selects exactly one workspace source, with a shared audience", () => {
  const path = config("generic");
  assert.equal(path.url, audience + "/w/" + first);
  assert.equal(path.audience, audience);
  assert.deepEqual(JSON.parse(path.text).mcpServers.querify, {
    type: "http",
    url: path.url,
  });
  assert.deepEqual(
    JSON.parse(config("generic", first, true).text).mcpServers.querify,
    {
      type: "http",
      url: audience,
      headers: { "X-Tenant-Id": first },
    },
  );
});

test("Workspace URLs and headers use the canonical lowercase workspace ID", () => {
  for (const client of [
    "generic",
    "dotnet",
    "copilot",
    "claude",
    "codex",
  ] as const) {
    assert.deepEqual(config(client, first.toUpperCase()), config(client));
  }
});

test("The .NET client explicitly requests the shared audience and selected scopes", () => {
  const path = config("dotnet");
  assert.ok(path.text.includes('Endpoint = new Uri("' + path.url + '")'));
  assert.ok(path.text.includes('["audience"] = "' + audience + '"'));
  assert.ok(
    path.text.includes('ScopeSelector = _ => ["planning:read", "tenant:read"]'),
  );
  assert.doesNotMatch(path.text, /X-Tenant-Id/);
  const header = config("dotnet", second, true);
  assert.equal(header.url, audience);
  assert.ok(header.text.includes('["X-Tenant-Id"] = "' + second + '"'));
});

test("VS Code with Copilot uses its native OAuth field and no unsupported scope fields", () => {
  const result = config("copilot");
  assert.equal(result.url, audience);
  assert.deepEqual(JSON.parse(result.text).mcpServers.querify, {
    type: "http",
    url: audience,
    headers: { "X-Tenant-Id": first },
    oauthClientId: "CLIENT_ID",
    tools: ["*"],
  });
});

test("Claude Code uses add-json with a static client, callback and space-separated scopes", () => {
  const result = config("claude");
  const command = /^claude mcp add-json querify '([^']+)'$/s.exec(result.text);
  assert.ok(command);
  assert.deepEqual(JSON.parse(command[1]), {
    type: "http",
    url: audience,
    headers: { "X-Tenant-Id": first },
    oauth: {
      clientId: "CLIENT_ID",
      callbackPort: 8080,
      scopes: scopes.join(" "),
    },
  });
});

test("Codex uses Streamable HTTP fields and a pre-registered OAuth client in TOML", () => {
  const result = config("codex");
  assert.equal(result.url, audience);
  assert.ok(
    result.text.includes('http_headers = { "X-Tenant-Id" = "' + first + '" }'),
  );
  assert.ok(result.text.includes('scopes = ["planning:read", "tenant:read"]'));
  assert.ok(
    result.text.includes(
      '[mcp_servers.querify.oauth]\nclient_id = "CLIENT_ID"',
    ),
  );
});

test("Switching workspaces replaces the selected ID for every client, without copying credentials", () => {
  for (const client of [
    "generic",
    "dotnet",
    "copilot",
    "codex",
    "claude",
  ] as const) {
    const { text, url } = config(client, second);
    assert.ok(text.includes(second));
    assert.ok(!text.includes(first));
    assert.equal(
      url,
      client === "generic" || client === "dotnet"
        ? audience + "/w/" + second
        : audience,
    );
    assert.doesNotMatch(
      text,
      /bearer|client[_-]?secret|access[_-]?token|:write/i,
    );
  }
});

test("An empty scope selection cannot export settings that could request provider defaults", () => {
  const result = clientConfig(audience, first, "codex", false, []);
  assert.equal(result?.url, audience);
  assert.equal(result?.text, "");
});

test("Only a public MCP URL or loopback and a valid workspace may reach copied settings", () => {
  for (const base of [
    "http://localhost:5060",
    "http://127.0.0.1",
    "http://[::1]:5060",
  ]) {
    assert.ok(clientConfig(base + "/api/mcp", first, "generic", false, scopes));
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
  ]) {
    assert.equal(clientConfig(url, first, "claude", false, scopes), null);
  }
  for (const id of [
    "",
    "not-an-id",
    first + "/../x",
    "00000000-0000-0000-0000-000000000000",
  ]) {
    assert.equal(clientConfig(audience, id, "generic", false, scopes), null);
  }
});
