import {
  useCallback,
  useEffect,
  useRef,
  useState,
  type PropsWithChildren,
} from "react";
import { createAuth0Client, type Auth0Client } from "@auth0/auth0-spa-js";
import { AuthContext } from "@/platform/auth/auth-context";
import { portalReturnPath } from "@/platform/auth/return-path";
import { RuntimeEnv } from "@/platform/runtime/env";
import type { AuthStatus, PortalUser } from "@/platform/auth/types";
import { translateText } from "@/shared/lib/i18n-core";

const loginUri = `${window.location.origin}${RuntimeEnv.baseUrl}login`;
const redirectUri = RuntimeEnv.auth0RedirectUri || loginUri;
const isConfigured = Boolean(
  RuntimeEnv.auth0ClientId && RuntimeEnv.auth0Domain,
);

function needsLogin(error: unknown) {
  return (
    error instanceof Error &&
    "error" in error &&
    ["login_required", "missing_refresh_token", "invalid_grant"].includes(
      String(error.error),
    )
  );
}

export function PortalAuthProvider({ children }: PropsWithChildren) {
  const [status, setStatus] = useState<AuthStatus>("booting");
  const [user, setUser] = useState<PortalUser>();
  const [returnPath, setReturnPath] = useState<string>();
  const [error, setError] = useState<string>();
  const clientRef = useRef<Auth0Client | null>(null);

  const resetSession = useCallback(() => {
    setUser(undefined);
    setReturnPath(undefined);
    setStatus("unauthenticated");
    setError(undefined);
  }, []);

  useEffect(() => {
    if (!isConfigured) {
      setStatus("unauthenticated");
      setError(
        translateText(
          "Auth0 is not fully configured. Set VITE_AUTH0_CLIENT_ID to enable login.",
        ),
      );
      return;
    }

    let mounted = true;
    const boot = async () => {
      try {
        const client = await createAuth0Client({
          domain: RuntimeEnv.auth0Domain,
          clientId: RuntimeEnv.auth0ClientId,
          authorizationParams: {
            audience: RuntimeEnv.auth0Audience,
            scope: "openid profile email offline_access",
            redirect_uri: redirectUri,
          },
          cacheLocation: "localstorage",
          useRefreshTokens: true,
          useRefreshTokensFallback: true,
        });
        if (!mounted) return;
        clientRef.current = client;

        const params = new URLSearchParams(window.location.search);
        if (
          window.location.pathname ===
            new URL(redirectUri, window.location.origin).pathname &&
          params.has("state") &&
          (params.has("code") || params.has("error"))
        ) {
          const result = await client.handleRedirectCallback();
          if (!mounted) return;
          setReturnPath(portalReturnPath(result.appState?.nextPath));
        }

        const profile = await client.getUser();
        if (!mounted) return;
        if (!profile?.sub) {
          resetSession();
          return;
        }
        setUser({ id: profile.sub, email: profile.email, name: profile.name });
        setStatus("ready");
      } catch (bootError) {
        if (!mounted) return;
        if (needsLogin(bootError)) {
          resetSession();
          return;
        }
        setStatus("error");
        setError(translateText("Unable to initialize Auth0."));
      }
    };
    void boot();
    return () => {
      mounted = false;
      clientRef.current = null;
    };
  }, [resetSession]);

  // The SDK serves cached tokens and renews them when needed. A different subject
  // must never execute a request created under the previous account.
  const getAccessToken = useCallback(async () => {
    const client = clientRef.current;
    if (!client || !user)
      throw new Error(translateText("Sign in again to continue."));
    try {
      const token = await client.getTokenSilently();
      const profile = await client.getUser();
      if (client === clientRef.current && profile?.sub === user.id)
        return token;
    } catch (tokenError) {
      if (!needsLogin(tokenError))
        throw new Error(translateText("Unable to initialize Auth0."));
    }

    resetSession();
    throw new Error(translateText("Your session expired. Sign in again."));
  }, [resetSession, user]);

  async function login(nextPath?: string) {
    const client = clientRef.current;
    if (!client) {
      setError(translateText("Auth0 client is not ready."));
      return;
    }
    await client.loginWithRedirect({
      appState: { nextPath: portalReturnPath(nextPath) },
    });
  }

  async function logout() {
    const client = clientRef.current;
    clientRef.current = null;
    resetSession();
    await client?.logout({
      logoutParams: { returnTo: RuntimeEnv.auth0LogoutUri || loginUri },
    });
  }

  return (
    <AuthContext.Provider
      value={{
        isConfigured,
        status,
        user,
        error,
        returnPath,
        login,
        logout,
        getAccessToken,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}
