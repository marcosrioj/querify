import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import {
  getUserProfile,
  updateUserProfile,
  type UserProfileUpdateRequestDto,
} from '@/domains/settings/settings-api';
import { translateText } from '@/shared/lib/i18n-core';
import { resolvePortalTimeZone } from '@/shared/lib/time-zone';
import { useAuth } from '@/platform/auth/use-auth';

const settingsKeys = {
  profile: ['portal', 'settings', 'profile'] as const,
};

export function useUserProfile() {
  const { getAccessToken, status, user } = useAuth();

  return useQuery({
    queryKey: [...settingsKeys.profile, user?.id],
    queryFn: () => getUserProfile(getAccessToken),
    enabled: status === 'ready',
    staleTime: 60_000,
  });
}

export function useUpdateUserProfile() {
  const { getAccessToken } = useAuth();
  const queryClient = useQueryClient();

  return useMutation({
    mutationKey: ['portal', 'settings', 'update-profile'],
    mutationFn: (body: UserProfileUpdateRequestDto) => updateUserProfile(getAccessToken, body),
    onSuccess: async () => {
      toast.success(translateText('Profile settings saved.'));
      await queryClient.invalidateQueries({ queryKey: settingsKeys.profile });
    },
  });
}

export function usePortalTimeZone() {
  const profileQuery = useUserProfile();

  return resolvePortalTimeZone(profileQuery.data?.timeZone);
}
