export const scopeGroups = {
  Base: ["knowledge:read", "knowledge:write"],
  Planning: ["planning:read", "planning:write"],
  Gmail: ["mail:read", "mail:send", "mail:write"],
  Activity: ["activity:read", "activity:write"],
  Tenant: ["tenant:read"],
};

function validAudience(value: string) {
  // Reject userinfo, query strings, fragments and non-MCP paths before displaying the address.
  if (!/^https?:\/\/[a-z\d.\-:\[\]]+\/api\/mcp$/i.test(value)) return false;
  try {
    const url = new URL(value);
    return (
      url.pathname === "/api/mcp" &&
      (url.protocol === "https:" ||
        url.hostname === "localhost" ||
        url.hostname === "[::1]" ||
        /^127\.\d+\.\d+\.\d+$/.test(url.hostname))
    );
  } catch {
    return false;
  }
}

export function workspaceConnection(audience: string, id: string) {
  const workspaceId = id.toLowerCase();
  if (
    !validAudience(audience) ||
    !/^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/.test(workspaceId) ||
    workspaceId === "00000000-0000-0000-0000-000000000000"
  )
    return null;

  return {
    audience,
    workspaceId,
    workspaceUrl: `${audience}/w/${workspaceId}`,
  };
}
