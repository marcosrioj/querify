import type { MailStatus } from "./types";

type Delivery = Pick<MailStatus, "lastPushUtc" | "verificationRequestedUtc">;

export function awaitingPush(status: Delivery) {
  return (
    !!status.verificationRequestedUtc &&
    (!status.lastPushUtc ||
      Date.parse(status.lastPushUtc) <
        Date.parse(status.verificationRequestedUtc))
  );
}

export function pushPollInterval(status?: Delivery, now = Date.now()) {
  if (!status?.verificationRequestedUtc || !awaitingPush(status)) return false;
  const age = now - Date.parse(status.verificationRequestedUtc);
  return age >= 0 && age < 45000 ? 4000 : false;
}
