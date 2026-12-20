export const clients = {
  generic: "Generic JSON",
  copilot: "VS Code + Copilot",
  claude: "Claude Code",
  codex: "Codex CLI",
  dotnet: "Custom .NET client",
};

export type McpClient = keyof typeof clients;

export const guides: Record<McpClient, string> = {
  generic:
    "https://modelcontextprotocol.io/specification/latest/basic/authorization",
  copilot:
    "https://code.visualstudio.com/docs/agents/reference/mcp-configuration",
  claude: "https://code.claude.com/docs/en/mcp",
  codex:
    "https://learn.chatgpt.com/docs/extend/mcp?surface=cli#oauth-client-registration-and-callbacks",
  dotnet:
    "https://csharp.sdk.modelcontextprotocol.io/v2/concepts/transports/transports.html",
};

export function supportsWorkspaceUrl(client: McpClient) {
  return client === "generic" || client === "dotnet";
}

function validAudience(value: string) {
  // Only interpolate a plain HTTP(S) host, optional port and exact MCP path
  // into the terminal commands. Never echo userinfo, query data or fragments.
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

export function clientConfig(
  audience: string,
  id: string,
  client: McpClient,
  useHeader: boolean,
  scopes: string[],
) {
  const workspaceId = id.toLowerCase();
  if (
    !validAudience(audience) ||
    !/^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/.test(workspaceId) ||
    workspaceId === "00000000-0000-0000-0000-000000000000"
  )
    return null;

  const header = useHeader || !supportsWorkspaceUrl(client);
  const url = header ? audience : `${audience}/w/${workspaceId}`;
  if (!scopes.length) return { audience, url, header, text: "" };
  const headers = header ? { "X-Tenant-Id": workspaceId } : undefined;
  const server = { type: "http", url, headers };
  const list = scopes.map((value) => JSON.stringify(value)).join(", ");
  let text: string;
  switch (client) {
    case "codex":
      text = `[mcp_servers.querify]
url = "${url}"
http_headers = { "X-Tenant-Id" = "${workspaceId}" }
scopes = [${list}]

[mcp_servers.querify.oauth]
client_id = "CLIENT_ID"`;
      break;
    case "claude": {
      const oauth = {
        clientId: "CLIENT_ID",
        callbackPort: 8080,
        scopes: scopes.join(" "),
      };
      text = `claude mcp add-json querify '${JSON.stringify({ ...server, oauth }, null, 2)}'`;
      break;
    }
    case "dotnet":
      text = `var options = new HttpClientTransportOptions
{
    Endpoint = new Uri("${url}"),
    TransportMode = HttpTransportMode.StreamableHttp,${
      header
        ? `
    AdditionalHeaders = new Dictionary<string, string>
    {
        ["X-Tenant-Id"] = "${workspaceId}"
    },`
        : ""
    }
    OAuth = new ClientOAuthOptions
    {
        ClientId = "CLIENT_ID",
        RedirectUri = redirectUri,
        AuthorizationCallbackHandler = signIn,
        ScopeSelector = _ => [${list}],
        AdditionalAuthorizationParameters = { ["audience"] = "${audience}" }
    }
};`;
      break;
    case "generic":
    case "copilot": {
      const querify =
        client === "copilot"
          ? { ...server, oauthClientId: "CLIENT_ID", tools: ["*"] }
          : server;
      text = JSON.stringify({ mcpServers: { querify } }, null, 2);
      break;
    }
  }
  return { audience, url, header, text };
}
