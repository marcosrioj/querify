import type { RouteObject } from "react-router-dom";
import { WorkspaceBoundary } from "@/domains/modules/workspace-boundary";
import { Navigate } from "react-router-dom";

export const PlanningRoutes: RouteObject[] = [
  {
    path: "planning",
    Component: WorkspaceBoundary,
    children: [
      { index: true, element: <Navigate to="today" replace /> },
      {
        path: "today",
        handle: { navKey: "today", title: "Today" },
        lazy: async () => ({ Component: (await import("./today")).Today }),
      },
      ...["inbox", "tasks"].map((path) => ({
        path,
        handle: { navKey: path, title: path === "tasks" ? "Tasks" : "Inbox" },
        lazy: async () => ({ Component: (await import("./tasks")).Tasks }),
      })),
      {
        path: "events",
        handle: { navKey: "calendar", title: "Calendar" },
        lazy: async () => ({
          Component: (await import("./calendar")).Calendar,
        }),
      },
      {
        path: "activity",
        handle: { navKey: "planning-activity", title: "Activity" },
        lazy: async () => ({ Component: (await import("./history")).Activity }),
      },
      ...["tasks", "events"].flatMap((kind) =>
        ["", "/edit"].map((suffix) => ({
          path: kind + "/:id" + suffix,
          handle: {
            navKey: kind === "tasks" ? "tasks" : "calendar",
            title: kind === "tasks" ? "Task" : "Event",
          },
          lazy: async () => ({
            Component: (await import("./record")).RecordPage,
          }),
        })),
      ),
    ],
  },
];
