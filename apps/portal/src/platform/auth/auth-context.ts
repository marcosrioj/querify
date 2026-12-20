import { createContext } from 'react';
import type { AuthStatus, GetAccessToken, PortalUser } from '@/platform/auth/types';

export type AuthContextValue = {
  isConfigured: boolean;
  status: AuthStatus;
  returnPath?: string;
  user?: PortalUser;
  error?: string;
  login: (nextPath?: string) => Promise<void>;
  logout: () => Promise<void>;
  getAccessToken: GetAccessToken;
};

export const AuthContext = createContext<AuthContextValue | undefined>(undefined);
