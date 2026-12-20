import assert from "node:assert/strict";
import test, { type TestContext } from "node:test";
import { fileURLToPath } from "node:url";
import { createServer } from "vite";
import { TenantEdition } from "../src/shared/constants/backend-enums";
import { portalLanguageOptions } from "../src/shared/lib/language";

async function loadPortal(t: TestContext) {
  // Use the Portal's import.meta.env and locale loaders without opening a port.
  const vite = await createServer({
    root: fileURLToPath(new URL("..", import.meta.url)),
    envFile: false,
    server: { middlewareMode: true, ws: false, watch: null },
    optimizeDeps: { noDiscovery: true },
  });
  t.after(() => vite.close());
  return vite;
}

const workspace = "860c3418-4ebc-4a73-ad31-fbb298560b49";
const other = "20acade5-afa1-4402-be47-fcd12730b2e3";
const getAccessToken = async () => "synthetic";

function captureRequests(t: TestContext) {
  const requests: Request[] = [];
  t.mock.method(globalThis, "fetch", async (url: string, init: RequestInit) => {
    requests.push(new Request(url, init));
    return Response.json(true);
  });
  return requests;
}

async function checkRequest(
  request: Request,
  method: string,
  path: string,
  body?: object,
) {
  const url = new URL(request.url);
  assert.equal(request.method, method);
  assert.equal(url.pathname, path);
  assert.equal(url.search, "");
  assert.equal(request.headers.get("X-Tenant-Id"), workspace);
  if (body) assert.deepEqual(await request.json(), body);
  else assert.equal(request.body, null);
}

test("Member list, invitation and removal send the workspace only in X-Tenant-Id", async (t) => {
  const vite = await loadPortal(t);
  const members = await vite.ssrLoadModule("/src/domains/members/api.ts");
  const requests = captureRequests(t);
  const member = { name: "Test", email: "member@example.test" };
  const id = "5e20c75e-4716-40b8-8229-4d641415ae87";

  await members.getTenantUsers(getAccessToken, workspace);
  await members.addTenantMember(getAccessToken, workspace, {
    ...member,
    tenantId: other,
  });
  await members.deleteTenantUser(getAccessToken, workspace, id);

  const base = "/api/tenant/tenant-users";
  assert.equal(requests.length, 3);
  await checkRequest(requests[0], "GET", base + "/get-all");
  await checkRequest(requests[1], "POST", base + "/add-tenant-member", member);
  await checkRequest(requests[2], "DELETE", base + "/" + id);
});

test("Client key reads and rotations send the workspace only in X-Tenant-Id", async (t) => {
  const vite = await loadPortal(t);
  const tenants = await vite.ssrLoadModule("/src/domains/tenants/api.ts");
  const requests = captureRequests(t);

  await tenants.getTenantClientKey(getAccessToken, workspace);
  await tenants.generateTenantClientKey(getAccessToken, workspace);

  const base = "/api/tenant/tenants";
  assert.equal(requests.length, 2);
  await checkRequest(requests[0], "GET", base + "/get-client-key");
  await checkRequest(requests[1], "POST", base + "/generate-new-client-key");
});

test("Workspace settings require a selection and post only name and edition to update", async (t) => {
  const vite = await loadPortal(t);
  const { updateTenant } = await vite.ssrLoadModule(
    "/src/domains/tenants/api.ts",
  );
  const requests = captureRequests(t);
  const settings = { name: "Alpha", edition: TenantEdition.Starter };

  assert.throws(() => updateTenant(getAccessToken, undefined, settings), {
    status: 400,
  });
  await updateTenant(getAccessToken, workspace, {
    ...settings,
    tenantId: other,
  });

  assert.equal(requests.length, 1);
  await checkRequest(
    requests[0],
    "POST",
    "/api/tenant/tenants/update",
    settings,
  );
});

test("Workspace 403s use the localized access message and preserve owner-only feedback", async (t) => {
  const vite = await loadPortal(t);
  const { portalRequest } = await vite.ssrLoadModule(
    "/src/platform/api/http-client.ts",
  );
  const { ApiError, toErrorMessage } = await vite.ssrLoadModule(
    "/src/platform/api/api-error.ts",
  );
  const { setCurrentPortalLanguage } = await vite.ssrLoadModule(
    "/src/shared/lib/i18n-core.ts",
  );
  const { loadMessages, messagesByLanguage } = await vite.ssrLoadModule(
    "/src/shared/lib/i18n/messages.ts",
  );

  const unavailable =
    "The selected workspace is not available for the current user.";
  const ownerOnly = "Only the workspace owner can perform this action.";
  const fetch = t.mock.method(globalThis, "fetch");
  async function check(payload: object, expected: string) {
    fetch.mock.mockImplementation(() =>
      Promise.resolve(Response.json(payload, { status: 403 })),
    );
    await assert.rejects(
      portalRequest({
        service: "tenant",
        path: "/api/tenant/tenants/get-client-key",
        getAccessToken,
        tenantId: workspace,
      }),
      (error) => {
        assert.ok(error instanceof ApiError);
        assert.equal(error.status, 403);
        assert.equal(toErrorMessage(error), expected);
        return true;
      },
    );
  }

  const denied = "You do not have access to this workspace.";
  await check(
    { ErrorCode: 403, MessageError: unavailable, Data: null },
    denied,
  );
  await check({ messageError: unavailable }, denied);
  await check({ MessageError: ownerOnly }, ownerOnly);
  await check({}, denied);
  for (const { code } of portalLanguageOptions) {
    setCurrentPortalLanguage(await loadMessages(code));
    await check(
      { MessageError: unavailable },
      messagesByLanguage[code][denied],
    );
  }
});
