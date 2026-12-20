import { fileURLToPath } from "node:url";

// This operator check runs outside the Portal. It needs no API keys or user login.
export async function checkDiscovery(domain, request = fetch) {
  if (!domain || !/^[a-z0-9.-]+$/i.test(domain)) {
    throw new Error("Supply the Auth0 domain without a scheme or path.");
  }
  const issuer = new URL("https://" + domain).href;
  const response = await request(
    issuer + ".well-known/oauth-authorization-server",
    {
      credentials: "omit",
      redirect: "error",
      signal: AbortSignal.timeout(10000),
    },
  );
  if (!response.ok)
    throw new Error("Discovery returned HTTP " + response.status);
  const doc = await response.json();
  const problems = [];
  if (doc.issuer !== issuer)
    problems.push("The issuer must match the configured Auth0 domain.");
  for (const field of ["authorization_endpoint", "token_endpoint"]) {
    if (
      !URL.canParse(doc[field]) ||
      new URL(doc[field]).protocol !== "https:"
    ) {
      problems.push("Expected HTTPS for " + field + ".");
    }
  }
  const supports = (values, value) =>
    Array.isArray(values) && values.includes(value);
  if (
    !supports(doc.response_types_supported, "code") ||
    !supports(doc.code_challenge_methods_supported, "S256")
  ) {
    problems.push("Enable authorization code with PKCE S256.");
  }
  const methods = doc.token_endpoint_auth_methods_supported;
  if (!supports(methods, "none")) {
    problems.push(
      "The issuer must advertise public client authentication (none).",
    );
  }
  return problems;
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  try {
    if (process.argv.length !== 3)
      throw new Error("Supply only the Auth0 domain.");
    const problems = await checkDiscovery(process.argv[2]);
    for (const problem of problems) console.error(problem);
    if (problems.length) process.exitCode = 1;
    else
      console.log(
        "Discovery checks passed. Verify each callback, resource and grant in staging.",
      );
  } catch (error) {
    console.error(error.message);
    process.exitCode = 1;
  }
}
