import assert from "node:assert/strict";
import test from "node:test";
import { checkDiscovery } from "../scripts/check-mcp-oauth.mjs";

const domain = "login.example.org";
const issuer = "https://" + domain + "/";
const metadata = {
  issuer,
  authorization_endpoint: issuer + "authorize",
  token_endpoint: issuer + "oauth/token",
  response_types_supported: ["code"],
  code_challenge_methods_supported: ["S256"],
  token_endpoint_auth_methods_supported: ["none", "client_secret_basic"],
};
const serve = (changes: object) => async () =>
  Response.json({ ...metadata, ...changes });

test("Operator check uses only public discovery, with no redirects or credentials", async () => {
  const seen: string[] = [];
  const fetcher = async (url: string, options: RequestInit) => {
    seen.push(url);
    assert.equal(options.redirect, "error");
    assert.equal(options.credentials, "omit");
    assert.equal(options.headers, undefined);
    assert.equal(options.body, undefined);
    return Response.json(metadata);
  };
  assert.deepEqual(await checkDiscovery(domain, fetcher), []);
  assert.deepEqual(seen, [issuer + ".well-known/oauth-authorization-server"]);
});

test("Public clients are supported regardless of the authentication method order", async () => {
  const fetcher = serve({
    token_endpoint_auth_methods_supported: ["client_secret_basic", "none"],
  });
  assert.deepEqual(await checkDiscovery(domain, fetcher), []);
});

test("Issuer mismatch, missing public flow, missing endpoints and failed discovery block rollout", async () => {
  for (const invalid of [
    { issuer: "https://other.example.org/" },
    { authorization_endpoint: undefined },
    { token_endpoint: "http://login.example.org/token" },
    { response_types_supported: ["token"] },
    { code_challenge_methods_supported: ["plain"] },
    { token_endpoint_auth_methods_supported: ["client_secret_basic"] },
  ]) {
    assert.ok((await checkDiscovery(domain, serve(invalid))).length);
  }
  await assert.rejects(
    checkDiscovery(domain, async () => new Response(null, { status: 404 })),
    /404/,
  );
});

test("Invalid domains fail before any request", async () => {
  let requests = 0;
  const fetcher = async () => {
    requests++;
    return Response.json(metadata);
  };
  for (const value of [
    "https://login.example.org",
    "test@host",
    "host/path",
    "host?key=test",
    "",
  ]) {
    await assert.rejects(checkDiscovery(value, fetcher), /domain/);
  }
  assert.equal(requests, 0);
});
