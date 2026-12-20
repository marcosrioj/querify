import { useState, type PropsWithChildren } from "react";
import { useQuery } from "@tanstack/react-query";
import { useUserProfile } from "@/domains/settings/settings-hooks";
import type { TenantSummaryDto } from "@/domains/tenants/types";
import { portalRequest } from "@/platform/api/http-client";
import { useAuth } from "@/platform/auth/use-auth";
import { activeWorkspaces, selectedWorkspace } from "./workspaces";
import { TenantContext } from "@/platform/tenant/tenant-context";
import { TenantUserRoleType } from "@/shared/constants/backend-enums";

const noMemberships: TenantSummaryDto[] = [];

function storedTenant(key: string) {
  try {
    return window.localStorage.getItem(key);
  } catch {
    return null;
  }
}

export function PortalTenantProvider({ children }: PropsWithChildren) {
  const { getAccessToken, status, user } = useAuth();
  const profile = useUserProfile();
  const storageKey = `querify.portal.currentTenantId:${user?.id}`;
  const [selection, setSelection] = useState(() =>
    user ? storedTenant(storageKey) : null,
  );
  const memberships = useQuery({
    queryKey: ["portal", "tenant-context", "tenants", user?.id],
    queryFn: ({ signal }) =>
      portalRequest<TenantSummaryDto[]>({
        service: "tenant",
        path: "/api/tenant/tenants/get-all",
        getAccessToken,
        signal,
      }),
    enabled: status === "ready" && profile.isSuccess,
    select: activeWorkspaces,
    refetchOnWindowFocus: true,
  });
  const tenants = memberships.isSuccess ? memberships.data : noMemberships;
  const currentTenant = selectedWorkspace(tenants, selection);

  async function selectTenant(tenantId: string) {
    const result = await memberships.refetch({ cancelRefetch: false });
    if (
      !result.isSuccess ||
      !result.data.some((tenant) => tenant.id === tenantId)
    ) {
      return false;
    }

    setSelection(tenantId);
    try {
      window.localStorage.setItem(storageKey, tenantId);
    } catch {
      // Selection remains available in memory when browser storage is blocked.
    }
    return true;
  }

  return (
    <TenantContext.Provider
      value={{
        tenants,
        currentTenant,
        currentTenantId: currentTenant?.id,
        isOwner: currentTenant?.currentUserRole === TenantUserRoleType.Owner,
        isLoading: profile.isLoading || memberships.isLoading,
        accessError: profile.error ?? memberships.error,
        isSwitchingTenant: memberships.isFetching,
        selectTenant,
      }}
    >
      {children}
    </TenantContext.Provider>
  );
}
