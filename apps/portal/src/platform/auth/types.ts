export type PortalUser = {
  id: string;
  email?: string;
  name?: string;
};

export type GetAccessToken = () => Promise<string>;

export type AuthStatus = "booting" | "ready" | "unauthenticated" | "error";
