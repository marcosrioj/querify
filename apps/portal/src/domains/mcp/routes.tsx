import type { RouteObject } from "react-router-dom";
import { WorkspaceBoundary } from "@/domains/modules/workspace-boundary";

export const McpRoutes: RouteObject[] = [
  {
    path: "mcp",
    Component: WorkspaceBoundary,
    children: [
      {
        index: true,
        handle: { navKey: "mcp", title: "MCP" },
        lazy: async () => ({ Component: (await import("./mcp-page")).McpPage }),
      },
    ],
  },
];
