import type { MailStatus } from "./types";
import { routeFor } from "./oauth";

type SavedGoogle = Pick<
  MailStatus,
  "googleClientId" | "googleClientSecretSet" | "pushOrigin"
>;

function validOrigin(input: string) {
  if (
    input.length > 1024 ||
    !/^https:\/\/[^/]/i.test(input) ||
    /[\s@?#\\]/.test(input)
  )
    return false;
  try {
    const { hostname, pathname, port } = new URL(input);
    const path = decodeURIComponent(pathname).toLowerCase();
    return (
      hostname.includes(".") &&
      !hostname.endsWith(".") &&
      !hostname.includes(":") &&
      !/^(\d+\.){3}\d+$/.test(hostname) &&
      !/\.(localhost|local)$/.test(hostname) &&
      port !== "0" &&
      !path.includes(routeFor("mail")) &&
      !path.includes("/api/integrations/mail")
    );
  } catch {
    return false;
  }
}

export function googleSettings(
  status: SavedGoogle,
  draft: { clientId: string; clientSecret: string; pushOrigin: string },
) {
  const clientId = draft.clientId.trim();
  const clientSecret = draft.clientSecret.trim() || null;
  const origin = draft.pushOrigin.trim();
  const pushOrigin = origin.replace(/\/+$/, "") || null;
  const changedId = clientId !== (status.googleClientId ?? "");
  const keepSecret = !changedId && status.googleClientSecretSet;
  const invalidClient =
    clientId.length > 512 ||
    !/^[a-zA-Z0-9_-]+\.apps\.googleusercontent\.com$/.test(clientId) ||
    (clientSecret ? !/^[!-~]{1,512}$/.test(clientSecret) : !keepSecret);
  const invalidOrigin = !!origin && !validOrigin(origin);
  return {
    body: { clientId, clientSecret, pushOrigin },
    keepSecret,
    replace: changedId && !!status.googleClientId,
    dirty: changedId || !!clientSecret || pushOrigin !== status.pushOrigin,
    invalidClient,
    invalidOrigin,
  };
}
