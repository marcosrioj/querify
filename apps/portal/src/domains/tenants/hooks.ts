import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import {
  createTenant,
  generateTenantClientKey,
  getTenantClientKey,
  updateTenant,
} from '@/domains/tenants/api';
import type { TenantCreateRequestDto, TenantUpdateRequestDto } from '@/domains/tenants/types';
import { useAuth } from '@/platform/auth/use-auth';
import { useTenant } from '@/platform/tenant/use-tenant';
import { translateText } from '@/shared/lib/i18n-core';

const tenantKeys = {
  workspace: (tenantId?: string) =>
    ['portal', 'tenant-domain', 'workspace', tenantId ?? 'none'] as const,
};

export function useTenantWorkspace() {
  const { getAccessToken, status } = useAuth();
  const { currentTenantId, isOwner } = useTenant();

  const clientKeyQuery = useQuery({
    queryKey: tenantKeys.workspace(currentTenantId),
    queryFn: () => getTenantClientKey(getAccessToken, currentTenantId),
    gcTime: 0,
    enabled: isOwner && status === 'ready' && Boolean(currentTenantId),
  });

  return {
    clientKeyQuery,
  };
}

export function useCreateTenantWorkspace() {
  const { getAccessToken } = useAuth();
  const { selectTenant } = useTenant();
  const queryClient = useQueryClient();

  return useMutation({
    mutationKey: ['portal', 'tenant-domain', 'create-workspace'],
    mutationFn: (body: TenantCreateRequestDto) => createTenant(getAccessToken, body),
    onSuccess: async (tenantId) => {
      toast.success(translateText('Workspace created.'));
      // A membership request started before creation may omit the new workspace.
      await queryClient.cancelQueries({
        queryKey: ['portal', 'tenant-context', 'tenants'],
      });
      if (!(await selectTenant(tenantId))) {
        toast.error(translateText('The selected workspace is not available for the current user.'));
      }
    },
  });
}

export function useUpdateTenantWorkspace() {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const queryClient = useQueryClient();

  return useMutation({
    mutationKey: ['portal', 'tenant-domain', 'update-workspace'],
    mutationFn: (body: TenantUpdateRequestDto) =>
      updateTenant(getAccessToken, currentTenantId, body),
    onSuccess: async () => {
      toast.success(translateText('Workspace settings saved.'));
      await Promise.all([
        queryClient.invalidateQueries({
          queryKey: ['portal', 'tenant-context', 'tenants'],
        }),
        queryClient.invalidateQueries({
          queryKey: ['portal', 'tenant-domain'],
        }),
      ]);
    },
  });
}

export function useGenerateClientKey() {
  const { getAccessToken } = useAuth();
  const { currentTenantId } = useTenant();
  const queryClient = useQueryClient();

  return useMutation({
    mutationKey: ['portal', 'tenant-domain', 'generate-client-key'],
    mutationFn: () => generateTenantClientKey(getAccessToken, currentTenantId),
    onSuccess: async () => {
      toast.success(translateText('A new public client key was generated.'));
      await queryClient.invalidateQueries({
        queryKey: tenantKeys.workspace(currentTenantId),
      });
    },
  });
}
