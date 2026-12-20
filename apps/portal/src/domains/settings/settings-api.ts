import type { GetAccessToken } from "@/platform/auth/types";
import { portalRequest } from '@/platform/api/http-client';

export type UserProfileDto = {
  givenName: string;
  surName?: string | null;
  email: string;
  phoneNumber: string;
  language?: string | null;
  timeZone?: string | null;
};

export type UserProfileUpdateRequestDto = {
  givenName: string;
  surName?: string | null;
  phoneNumber?: string | null;
  language?: string | null;
  timeZone?: string | null;
};

export function getUserProfile(getAccessToken: GetAccessToken) {
  return portalRequest<UserProfileDto>({
    service: 'tenant',
    path: '/api/user/user-profile',
    getAccessToken,
  });
}

export function updateUserProfile(
  getAccessToken: GetAccessToken,
  body: UserProfileUpdateRequestDto,
) {
  return portalRequest<boolean>({
    service: 'tenant',
    path: '/api/user/user-profile',
    method: 'PUT',
    getAccessToken,
    body,
  });
}
