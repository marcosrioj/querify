import test from "node:test";
import assert from "node:assert/strict";
import { googleSettings } from "../src/domains/integrations/google-settings";
import {
  awaitingPush,
  pushPollInterval,
} from "../src/domains/integrations/push";
import {
  captureCallback,
  redirect,
  signInTarget,
  takeCallback,
} from "../src/domains/integrations/oauth";

const origin = "https://portal.example.org";
const gmail = origin + "/app/integrations/gmail";
const target =
  "https://accounts.google.com/o/oauth2/v2/auth?state=fixture&redirect_uri=" +
  encodeURIComponent(gmail);
const plan =
  "https://auth.openai.com/api/accounts/authorize?state=fixture&redirect_uri=" +
  encodeURIComponent("http://127.0.0.1:1456/auth/callback");

const clientId = "123-demo.apps.googleusercontent.com";
const google = {
  googleClientId: clientId,
  googleClientSecretSet: true,
  pushOrigin: null,
};

test("Google settings send only the current user's three fields and require a new secret for a different client", () => {
  const draft = { clientId, clientSecret: "", pushOrigin: "" };
  const initial = googleSettings(
    { googleClientId: null, googleClientSecretSet: false, pushOrigin: null },
    draft,
  );
  assert.equal(initial.invalidClient, true);
  assert.equal(initial.replace, false);
  const legacy = googleSettings(
    { ...google, googleClientSecretSet: false },
    draft,
  );
  assert.equal(legacy.invalidClient, true);
  assert.equal(legacy.keepSecret, false);
  const unchanged = googleSettings(google, draft);
  assert.equal(unchanged.dirty, false);
  assert.equal(unchanged.invalidClient, false);
  const different = { ...draft, clientId: "other.apps.googleusercontent.com" };
  const edit = googleSettings(google, different);
  assert.equal(edit.replace, true);
  assert.equal(edit.invalidClient, true);
  assert.equal(edit.keepSecret, false);
  const fields = {
    ...draft,
    clientSecret: " synthetic ",
    tenantId: "ignored",
  };
  const rotation = googleSettings(google, fields);
  assert.equal(rotation.dirty, true);
  assert.equal(rotation.replace, false);
  assert.deepEqual(rotation.body, {
    clientId,
    clientSecret: "synthetic",
    pushOrigin: null,
  });
});

test("Gmail push accepts a public gateway prefix and leaves the tenant and profile path to the API", () => {
  const draft = {
    clientId,
    clientSecret: "",
    pushOrigin: " https://public.example.org/gateway/ ",
  };
  const edit = googleSettings(google, draft);
  assert.equal(edit.invalidOrigin, false);
  assert.equal(edit.dirty, true);
  assert.equal(edit.keepSecret, true);
  assert.deepEqual(edit.body, {
    clientId,
    clientSecret: null,
    pushOrigin: "https://public.example.org/gateway",
  });
  const clear = googleSettings(
    { ...google, pushOrigin: edit.body.pushOrigin },
    { ...draft, pushOrigin: " " },
  );
  assert.equal(clear.dirty, true);
  assert.equal(clear.body.pushOrigin, null);
  for (const pushOrigin of [
    "/",
    "http://api.example.org",
    "https://localhost",
    "https://dev.local",
    "https://127.0.0.1",
    "https://[::1]",
    "https://user@public.example.org",
    "https://public.example.org?tenant=abc",
    "https://public.example.org/#data",
    gmail,
    "https://public.example.org/api/integrations/mail/push/a/b",
    "https://public.example.org/gateway/%61pi/integrations/mail/push/a/b",
  ]) {
    assert.equal(
      googleSettings(google, { ...draft, pushOrigin }).invalidOrigin,
      true,
      pushOrigin,
    );
  }
});

test("Provider sign-in requires the exact provider, callback, and one state", () => {
  assert.equal(signInTarget("mail", target, origin).href, target);
  assert.equal(signInTarget("openai", plan, origin).href, plan);
  for (const destination of [
    plan,
    target + "&state=again",
    target + "&redirect_uri=" + origin,
    target.replace(".com/", ".com.invalid/"),
    target.replace("accounts", "user@accounts"),
    target.replace("state", "nonce"),
  ]) {
    assert.throws(() => signInTarget("mail", destination, origin));
  }
  assert.throws(() =>
    signInTarget("mail", target, "https://alternate.invalid"),
  );
  assert.throws(() =>
    signInTarget("openai", plan.replace("1456", "8080"), origin),
  );
});

test("Provider callbacks strip credentials, require the initiating workspace, and cannot be consumed twice", () => {
  const values = new Map<string, string>();
  const location = {
    origin,
    pathname: "/app/integrations/gmail",
    search: "?code=synthetic&state=fixture",
    hash: "",
    assign: () => {},
  };
  let address = "";
  Object.defineProperty(globalThis, "window", {
    value: {
      location,
      history: {
        replaceState: (_state: unknown, _title: string, url: string) => {
          address = url;
        },
      },
    },
  });
  Object.defineProperty(globalThis, "sessionStorage", {
    value: {
      getItem: (k: string) => values.get(k),
      setItem: (k: string, v: string) => values.set(k, v),
      removeItem: (k: string) => values.delete(k),
    },
  });
  redirect("mail", target, "a");
  captureCallback();
  assert.equal(address, location.pathname);
  assert.equal(takeCallback("mail", "b"), null);
  assert.equal(takeCallback("mail", "a"), undefined);
  redirect("mail", target, "a");
  captureCallback();
  assert.equal(takeCallback("mail", "a")?.code, "synthetic");
  assert.equal(takeCallback("mail", "a"), undefined);
  location.pathname = "/app/integrations/openai";
  location.hash = "#code=example&state=fixture&client_id=client";
  redirect("openai", plan, "a");
  captureCallback();
  assert.equal(takeCallback("openai", "a")?.clientId, "client");
});

test("A renewal waits for a new delivery and stops polling after 45 seconds", () => {
  const verificationRequestedUtc = "2026-01-10T02:30:00Z";
  const now = Date.parse(verificationRequestedUtc);
  const pending = {
    verificationRequestedUtc,
    lastPushUtc: "2026-01-10T02:29:59Z",
  };
  assert.equal(pushPollInterval(undefined, now), false);
  assert.equal(pushPollInterval({}, now), false);
  assert.equal(pushPollInterval({ verificationRequestedUtc }, now), 4000);
  assert.equal(awaitingPush(pending), true);
  assert.equal(pushPollInterval(pending, now + 44000), 4000);
  assert.equal(pushPollInterval(pending, now + 45000), false);
  const delivered = {
    verificationRequestedUtc,
    lastPushUtc: verificationRequestedUtc,
  };
  assert.equal(awaitingPush(delivered), false);
  assert.equal(pushPollInterval(delivered, now), false);
});
