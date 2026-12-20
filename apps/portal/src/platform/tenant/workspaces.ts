import type { TenantSummaryDto } from "@/domains/tenants/types";

export function activeWorkspaces(memberships: TenantSummaryDto[]) {
  return memberships.filter((tenant) => tenant.isActive);
}

export function selectedWorkspace(
  tenants: TenantSummaryDto[],
  selection: string | null,
) {
  return tenants.find((tenant) => tenant.id === selection) ?? tenants[0];
}
