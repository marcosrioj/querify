import assert from "node:assert/strict";
import test, { type TestContext } from "node:test";
import { fileURLToPath } from "node:url";
import { createServer } from "vite";
import {
  ChannelKind,
  displayChannelKind,
  TenantEdition,
} from "../src/shared/constants/backend-enums";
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

function captureRequests(t: TestContext, result: boolean | string = true) {
  const requests: Request[] = [];
  t.mock.method(globalThis, "fetch", async (url: string, init: RequestInit) => {
    requests.push(new Request(url, init));
    return Response.json(result);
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

test("Workspace creation omits tenant context and returns the new workspace ID", async (t) => {
  const vite = await loadPortal(t);
  const { createTenant } = await vite.ssrLoadModule(
    "/src/domains/tenants/api.ts",
  );
  const requests = captureRequests(t, workspace);
  const settings = { name: "Beta", edition: TenantEdition.Starter };
  const id = await createTenant(getAccessToken, {
    ...settings,
    tenantId: other,
  });

  assert.equal(id, workspace);
  assert.equal(requests.length, 1);
  const [request] = requests;
  const url = new URL(request.url);
  assert.equal(request.method, "POST");
  assert.equal(url.pathname, "/api/tenant/tenants/create");
  assert.equal(url.search, "");
  assert.equal(request.headers.has("X-Tenant-Id"), false);
  assert.deepEqual(await request.json(), settings);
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

test("Other uses 99 for new questions and recognizes 26 only for display", async (t) => {
  const vite = await loadPortal(t);
  const { questionFormSchema } = await vite.ssrLoadModule(
    "/src/domains/questions/schemas.ts",
  );
  const origin = questionFormSchema.shape.originChannel;
  assert.equal(ChannelKind.Other, 99);
  assert.equal(displayChannelKind(26), ChannelKind.Other);
  assert.equal(displayChannelKind(ChannelKind.Api), ChannelKind.Api);
  assert.equal(origin.safeParse(26).success, false);
  assert.equal(origin.parse("99"), 99);
});

test("Question and answer forms parse sort text as a nonnegative integer", async (t) => {
  const vite = await loadPortal(t);
  for (const domain of ["question", "answer"]) {
    const module = await vite.ssrLoadModule(
      `/src/domains/${domain}s/schemas.ts`,
    );
    const { sort } = module[`${domain}FormSchema`].shape;
    assert.equal(sort.parse("7"), 7);
    assert.equal(sort.parse(0), 0);
    for (const value of ["-1", "1.5", "abc"]) {
      assert.equal(sort.safeParse(value).success, false, domain);
    }
  }
});

test("Portal forms enforce model maxima and preserve stricter editorial limits", async (t) => {
  const vite = await loadPortal(t);
  for (const [domain, fields] of Object.entries({
    space: { name: 200, slug: 64, summary: 1000, language: 16 },
    source: { locator: 1000, mediaType: 100, metadataJson: 4000, language: 16 },
    question: { title: 1000, summary: 500 },
    answer: { headline: 250, body: 6000, authorLabel: 120 },
  })) {
    const module = await vite.ssrLoadModule(
      `/src/domains/${domain}s/schemas.ts`,
    );
    const { shape } = module[`${domain}FormSchema`];
    for (const [field, limit] of Object.entries(fields)) {
      const value = (size: number) =>
        field === "metadataJson"
          ? JSON.stringify("x".repeat(size - 2))
          : "x".repeat(size);
      const context = `${domain}.${field}`;
      assert.equal(shape[field].safeParse(value(limit)).success, true, context);
      assert.equal(
        shape[field].safeParse(value(limit + 1)).success,
        false,
        context,
      );
    }
  }
});
