import { createContext } from "react";
import type { TenantSummaryDto } from "@/domains/tenants/types";

export type TenantContextValue = {
  tenants: TenantSummaryDto[];
  currentTenantId?: string;
  currentTenant?: TenantSummaryDto;
  isLoading: boolean;
  accessError: Error | null;
  isOwner: boolean;
  isSwitchingTenant: boolean;
  selectTenant: (tenantId: string) => Promise<boolean>;
};

export const TenantContext = createContext<TenantContextValue | undefined>(
  undefined,
);
