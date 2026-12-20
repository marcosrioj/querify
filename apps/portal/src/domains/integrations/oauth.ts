import type { Provider } from "./types";

export const routeFor = (provider: Provider) =>
  "/app/integrations/" + (provider === "mail" ? "gmail" : "openai");
export const pathFor = (provider: Provider) =>
  provider === "mail" ? "/mail" : "/openai/chatgpt";

export function signInTarget(
  provider: Provider,
  value: string,
  origin: string,
) {
  const url = new URL(value);
  const expected =
    provider === "mail"
      ? "https://accounts.google.com/o/oauth2/v2/auth"
      : "https://auth.openai.com/api/accounts/authorize";
  const callback =
    provider === "mail"
      ? origin + routeFor(provider)
      : "http://127.0.0.1:1456/auth/callback";
  const params = url.searchParams;
  if (
    url.username ||
    url.password ||
    url.origin + url.pathname !== expected ||
    url.hash ||
    params.getAll("redirect_uri").length !== 1 ||
    params.get("redirect_uri") !== callback ||
    !params.get("state") ||
    params.getAll("state").length !== 1
  )
    throw new Error("Unexpected OAuth destination");
  return url;
}

const key = "querify.integrations.oauth";
export function redirect(provider: Provider, value: string, tenantId: string) {
  const url = signInTarget(provider, value, window.location.origin);
  sessionStorage.setItem(
    key,
    JSON.stringify([provider, tenantId, url.searchParams.get("state")]),
  );
  window.location.assign(url.href);
}

let pending: { provider: Provider; params: URLSearchParams } | undefined;

// Strip one-use credentials before the router and Auth0 process the location.
export function captureCallback() {
  for (const provider of ["mail", "openai"] as const) {
    if (window.location.pathname !== routeFor(provider)) continue;
    const params = new URLSearchParams(
      provider === "mail"
        ? window.location.search
        : window.location.hash.slice(1),
    );
    if (!params.has("code") && !params.has("error")) return;
    pending = { provider, params };
    window.history.replaceState(
      window.history.state,
      "",
      window.location.pathname,
    );
  }
}
export function takeCallback(provider: Provider, tenantId: string) {
  if (!pending || pending.provider !== provider) return;
  const { params } = pending;
  pending = undefined;
  const code = params.get("code"),
    state = params.get("state");
  let expected: string | null;
  try {
    expected = sessionStorage.getItem(key);
    sessionStorage.removeItem(key);
  } catch {
    return null;
  }
  if (
    params.has("error") ||
    !code ||
    !state ||
    params.getAll("code").length !== 1 ||
    params.getAll("state").length !== 1 ||
    expected !== JSON.stringify([provider, tenantId, state])
  )
    return null;
  return { code, state, clientId: params.get("client_id") };
}
