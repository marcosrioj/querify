export function portalReturnPath(
  value: unknown,
  origin = window.location.origin,
): string {
  const fallback = "/app/dashboard";
  if (
    typeof value !== "string" ||
    !value.startsWith("/app/") ||
    value.includes("\\")
  ) {
    return fallback;
  }
  const url = new URL(value, origin);
  return url.origin === origin && url.pathname.startsWith("/app/")
    ? url.pathname + url.search + url.hash
    : fallback;
}
