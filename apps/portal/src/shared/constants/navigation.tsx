import {
  BookOpenCheck,
  CircleDollarSign,
  CalendarDays,
  CalendarCheck2,
  ListChecks,
  Inbox,
  History,
  FolderKanban,
  Home,
  Mail,
  BrainCircuit,
  Cable,
  PlugZap,
  Settings,
  Tags,
  Users,
  UserRound,
  Waypoints,
  type LucideIcon,
} from "lucide-react";

export type NavigationItem = {
  key: string;
  label: string;
  description: string;
  path: string;
  icon: LucideIcon;
  ownerOnly?: boolean;
  activePaths?: string[];
  children?: NavigationItem[];
};

export type NavigationGroup = {
  key: string;
  label: string;
  items: NavigationItem[];
};

export const portalModules: NavigationItem[] = [
  {
    key: "qna",
    label: "Base",
    description: "Primary knowledge base",
    path: "/app/dashboard",
    icon: BookOpenCheck,
    children: [
      {
        key: "dashboard",
        label: "Home",
        description: "Attention queue and value proof",
        path: "/app/dashboard",
        icon: Home,
      },
      {
        key: "spaces",
        label: "Spaces",
        description: "Knowledge boundaries",
        path: "/app/spaces",
        icon: FolderKanban,
        activePaths: [
          "/app/spaces",
          "/app/questions",
          "/app/answers",
          "/app/activity",
        ],
      },
      {
        key: "sources",
        label: "Sources",
        description: "Evidence catalog",
        path: "/app/sources",
        icon: Waypoints,
      },
      {
        key: "tags",
        label: "Tags",
        description: "Reusable taxonomy",
        path: "/app/tags",
        icon: Tags,
      },
    ],
  },
  {
    key: "planning",
    label: "Planning",
    description: "Tasks and events",
    path: "/app/planning/today",
    icon: CalendarCheck2,
    children: [
      {
        key: "today",
        label: "Today",
        description: "Tasks and events",
        path: "/app/planning/today",
        icon: CalendarCheck2,
      },
      {
        key: "inbox",
        label: "Inbox",
        description: "Tasks",
        path: "/app/planning/inbox",
        icon: Inbox,
      },
      {
        key: "tasks",
        label: "Tasks",
        description: "Planning",
        path: "/app/planning/tasks",
        icon: ListChecks,
      },
      {
        key: "calendar",
        label: "Calendar",
        description: "Events",
        path: "/app/planning/events",
        icon: CalendarDays,
      },
      {
        key: "planning-activity",
        label: "Activity",
        description: "Planning",
        path: "/app/planning/activity",
        icon: History,
      },
    ],
  },
  {
    key: "integrations",
    label: "Integrations",
    description: "Provider connections",
    path: "/app/integrations/gmail",
    icon: Cable,
    children: [
      {
        key: "gmail",
        label: "Gmail",
        description: "Gmail",
        path: "/app/integrations/gmail",
        icon: Mail,
      },
      {
        key: "openai",
        label: "OpenAI",
        description: "OpenAI",
        path: "/app/integrations/openai",
        icon: BrainCircuit,
      },
      {
        key: "mcp",
        label: "MCP",
        description: "Model Context Protocol access for this workspace.",
        path: "/app/mcp",
        icon: PlugZap,
      },
    ],
  },
];

const portalNavigationGroups: NavigationGroup[] = [
  {
    key: "modules",
    label: "Modules",
    items: portalModules,
  },
  {
    key: "administration",
    label: "Administration",
    items: [
      {
        key: "members",
        label: "Members",
        description: "People and workspace roles",
        path: "/app/members",
        icon: Users,
      },
      {
        key: "billing",
        ownerOnly: true,
        label: "Billing",
        description: "Plan, invoices, and payments",
        path: "/app/billing",
        icon: CircleDollarSign,
      },
      {
        key: "settings",
        label: "Settings",
        description: "Workspace and integrations",
        path: "/app/settings/tenant",
        icon: Settings,
        activePaths: [
          "/app/settings/tenant",
          "/app/settings/general",
          "/app/settings/security",
        ],
      },
    ],
  },
  {
    key: "account",
    label: "Account",
    items: [
      {
        key: "profile",
        label: "Profile",
        description: "Language, time zone, and contact info",
        path: "/app/settings/profile",
        icon: UserRound,
        activePaths: ["/app/settings/profile"],
      },
    ],
  },
];

export function getNavigationGroups(isOwner: boolean) {
  return portalNavigationGroups.map((group) => ({
    ...group,
    items: group.items.filter((item) => isOwner || !item.ownerOnly),
  }));
}

const portalNavigation = portalNavigationGroups.flatMap((group) => group.items);

export function findPortalNavigationPath(
  key: string,
  items: NavigationItem[] = portalNavigation,
): NavigationItem[] {
  for (const item of items) {
    if (item.key === key) {
      return [item];
    }

    if (item.children) {
      const childPath = findPortalNavigationPath(key, item.children);

      if (childPath.length > 0) {
        return [item, ...childPath];
      }
    }
  }

  return [];
}
