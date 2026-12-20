import test from "node:test";
import assert from "node:assert/strict";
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
