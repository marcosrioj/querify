// Errors may contain query strings, account identifiers or signed URLs.
export function captureException(error: unknown) {
  console.error(
    "[Querify Portal]",
    error instanceof Error ? error.name : "Unexpected error",
  );
}
