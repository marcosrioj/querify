import { Outlet } from "react-router-dom";
import { useTenant } from "@/platform/tenant/use-tenant";
import { TenantRequiredState } from "./tenant-required-state";
import { DetailPageSkeleton } from "@/shared/ui";

export function WorkspaceBoundary() {
  const { currentTenantId, isLoading } = useTenant();
  if (isLoading) return <DetailPageSkeleton />;
  if (!currentTenantId) return <TenantRequiredState />;
  return <Outlet />;
}
