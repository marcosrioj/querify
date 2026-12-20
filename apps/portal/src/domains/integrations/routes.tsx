import type { RouteObject } from "react-router-dom";
import { Navigate } from "react-router-dom";
import { WorkspaceBoundary } from "@/domains/modules/workspace-boundary";

export const IntegrationRoutes: RouteObject[] = [
  {
    path: "integrations",
    Component: WorkspaceBoundary,
    children: [
      { index: true, element: <Navigate to="gmail" replace /> },
      {
        path: "gmail",
        handle: { navKey: "gmail", title: "Gmail" },
        lazy: async () => ({ Component: (await import("./mail")).Gmail }),
      },
      {
        path: "openai",
        handle: { navKey: "openai", title: "OpenAI" },
        lazy: async () => ({ Component: (await import("./openai")).OpenAi }),
      },
    ],
  },
];
