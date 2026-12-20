import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  portalRequest,
  requireTenantId,
  type RequestOptions,
} from "@/platform/api/http-client";
import { useAuth } from "@/platform/auth/use-auth";
import { useTenant } from "@/platform/tenant/use-tenant";

type Module = "planning" | "integrations";
type Write = Pick<RequestOptions, "path" | "body" | "query"> & {
  method: Exclude<RequestOptions["method"], "GET" | undefined>;
};

export function useModule(module: Module) {
  const { user, getAccessToken, status } = useAuth();
  const { currentTenantId } = useTenant();
  return {
    enabled: status === "ready" && Boolean(currentTenantId && user?.id),
    key: ["portal", module, currentTenantId, user?.id] as const,
    request: <T>(options: Omit<RequestOptions, "service" | "getAccessToken" | "tenantId">) =>
      portalRequest<T>({
        ...options,
        path: "/api/" + module + options.path,
        service: "tenant",
        getAccessToken,
        tenantId: requireTenantId(currentTenantId),
      }),
  };
}

export function useModuleQuery<T>(
  module: Module,
  path: string,
  query?: RequestOptions["query"],
  enabled = true,
  poll?: (data: T | undefined) => false | number,
) {
  const scope = useModule(module);
  return useQuery({
    queryKey: [...scope.key, path, query],
    queryFn: ({ signal }) => scope.request<T>({ path, query, signal }),
    enabled: scope.enabled && enabled,
    refetchOnWindowFocus: true,
    refetchInterval: poll ? (state) => poll(state.state.data) : false,
  });
}

function useWrites(module: Module) {
  const scope = useModule(module);
  const client = useQueryClient();
  const write = (action: Write) => scope.request<string | boolean>(action);
  const refresh = (actions: Write[]) => {
    const changed = new Set(actions.map(({ path }) => path.split("/")[1]));
    return client.invalidateQueries({
      queryKey: scope.key,
      predicate: ({ queryKey }) => {
        const path = String(queryKey[scope.key.length]);
        // A list change affects task selectors. Every planning write also appends to activity.
        if (path === "/activity") return true;
        if (path === "/reminders") return changed.has("events");
        if (path === "/tasks" && changed.has("lists")) return true;
        return changed.has(path.split("/")[1]);
      },
    });
  };
  return { scope, client, write, refresh };
}

export function useModuleWrite(module: Module, networkMode: "online" | "always" = "online") {
  const { scope, client, write, refresh } = useWrites(module);
  return useMutation({
    mutationKey: scope.key,
    networkMode,
    gcTime: 0,
    mutationFn: write,
    onSettled: (_, error, action) => {
      if (module === "planning" && !error && action.method === "DELETE") {
        // Avoid fetching a removed record while leaving its detail page.
        client.removeQueries({ queryKey: [...scope.key, action.path] });
      }
      if (!action.path.endsWith("/connect")) return refresh([action]);
    },
  });
}

export function useBatchWrite(module: Module) {
  const { scope, write, refresh } = useWrites(module);
  return useMutation({
    mutationKey: [...scope.key, "batch"],
    mutationFn: async (actions: Write[]) => {
      for (const action of actions) await write(action);
    },
    onSettled: (_, __, actions) => refresh(actions),
  });
}
