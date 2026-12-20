import { useRef, useState, type ReactNode } from "react";
import { Copy, KeyRound } from "lucide-react";
import { toast } from "sonner";
import { Field } from "@/domains/modules/controls";
import { useModuleWrite } from "@/domains/modules/query-keys";
import { useTenant } from "@/platform/tenant/use-tenant";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import {
  Badge,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  ConfirmAction,
  Input,
  Textarea,
} from "@/shared/ui";
import { googleSettings } from "./google-settings";
import { routeFor } from "./oauth";
import type { MailStatus } from "./types";

const clientHelp = "Check the Google client ID and secret.";
const originHelp =
  "For notifications only. Enter the HTTPS base URL of the Tenant Public API. Querify adds the workspace and profile IDs.";
const redirectHelp =
  "Create a web application client. Add this exact redirect URI to its authorized redirects.";
const pushHelp =
  "Use this URL for both the push endpoint and the OIDC audience in Google Cloud Pub/Sub.";

function CopyUrl({
  label,
  hint,
  url,
}: {
  label: string;
  hint: string;
  url: string;
}) {
  const { t } = usePortalI18n();
  const input = useRef<HTMLTextAreaElement>(null);
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(url);
      toast.success(t("Copied"));
    } catch {
      input.current?.focus();
      input.current?.select();
      toast.info(t("Copy the selected URL manually."));
    }
  };
  return (
    <div className="grid min-w-0 gap-2 sm:grid-cols-[minmax(0,1fr)_auto] sm:items-end">
      <Field label={label} hint={hint}>
        <Textarea
          ref={input}
          readOnly
          rows={2}
          className="field-sizing-content min-h-9 min-w-0 resize-none break-all bg-muted/50 py-2 font-mono text-xs leading-5"
          dir="ltr"
          value={url}
          onFocus={(e) => e.target.select()}
        />
      </Field>
      <Button
        type="button"
        variant="outline"
        onClick={copy}
        aria-label={t("Copy") + " · " + t(label)}
      >
        <Copy /> {t("Copy")}
      </Button>
    </div>
  );
}

function Guide({
  initial,
  children,
}: {
  initial: boolean;
  children: ReactNode;
}) {
  const { t } = usePortalI18n();
  return (
    <details
      open={initial}
      className="min-w-0 text-sm leading-6 [overflow-wrap:anywhere]"
    >
      <summary className="cursor-pointer font-medium text-primary">
        {t("Setup guide")}
      </summary>
      <ol className="mt-2 list-decimal space-y-2 ps-5 marker:font-medium">
        {children}
      </ol>
    </details>
  );
}

function Resource({ href, children }: { href: string; children: ReactNode }) {
  return (
    <a
      className="text-primary underline underline-offset-2"
      href={href}
      target="_blank"
      rel="noreferrer"
    >
      {children} ↗
    </a>
  );
}

export function PushEndpoint({ status }: { status: MailStatus }) {
  const { currentTenant } = useTenant();
  const { t } = usePortalI18n();
  return (
    <div className="grid min-w-0 gap-3 text-sm [overflow-wrap:anywhere]">
      {status.pushEndpoint && status.pushEndpointChanged && (
        <p role="alert" className="font-medium">
          {t(
            "The URL changed. Update the endpoint and audience in Pub/Sub, save here, then renew notifications.",
          )}
        </p>
      )}
      {status.pushEndpoint ? (
        <>
          <p>
            <bdi>{currentTenant?.name}</bdi>
            {status.email && (
              <>
                {" "}
                · <bdi>{status.email}</bdi>
              </>
            )}
          </p>
          <CopyUrl
            label="Push endpoint"
            hint={pushHelp}
            url={status.pushEndpoint}
          />
          <p>{t(pushHelp)}</p>
          <Guide initial={!status.pushConfigured}>
            <li>
              {t(
                "In the same project, create a Pub/Sub topic and grant Pub/Sub Publisher to the Gmail service account.",
              )}{" "}
              <code dir="ltr" className="select-all">
                gmail-api-push@system.gserviceaccount.com
              </code>{" "}
              <Resource href="https://developers.google.com/workspace/gmail/api/guides/push">
                Gmail API
              </Resource>
              {" · "}
              <Resource href="https://console.cloud.google.com/cloudpubsub/topic/list">
                {t("Topic")}
              </Resource>
            </li>
            <li>
              {t(
                "Create an authenticated push subscription with a dedicated service account. Allow Pub/Sub to sign tokens for it.",
              )}{" "}
              <Resource href="https://docs.cloud.google.com/pubsub/docs/authenticate-push-subscriptions">
                Google Cloud Pub/Sub
              </Resource>
              {" · "}
              <Resource href="https://console.cloud.google.com/cloudpubsub/subscription/list">
                {t("Subscription")}
              </Resource>
            </li>
            {status.connected && (
              <li>
                {t(
                  "Enter the three values below, save and start notifications. Check for a verified delivery.",
                )}
              </li>
            )}
          </Guide>
          <p className="text-muted-foreground">
            {t(
              "For the same mailbox, use one topic and a separate subscription for each workspace. Sorting in multiple workspaces may duplicate charges.",
            )}
          </p>
        </>
      ) : (
        <p>{t(originHelp)}</p>
      )}
    </div>
  );
}

export function GoogleSettings({
  status,
  children,
}: {
  status: MailStatus;
  children: ReactNode;
}) {
  const { t } = usePortalI18n();
  const { currentTenant } = useTenant();
  const write = useModuleWrite("integrations");
  const initial = {
    clientId: status.googleClientId ?? "",
    clientSecret: "",
    pushOrigin: status.pushOrigin ?? "",
  };
  const [draft, set] = useState(initial);
  const { body, keepSecret, dirty, replace, invalidClient, invalidOrigin } =
    googleSettings(status, draft);
  const input = (name: keyof typeof draft) => ({
    disabled: write.isPending,
    dir: "ltr",
    spellCheck: false,
    autoComplete: "off",
    value: draft[name],
    onChange: (e: React.ChangeEvent<HTMLInputElement>) =>
      set({ ...draft, [name]: e.target.value }),
  });
  const disabled = write.isPending || !dirty || invalidClient || invalidOrigin;
  const save = async () => {
    if (disabled) return;
    try {
      await write.mutateAsync({ method: "PUT", path: "/mail/google", body });
      toast.success(t("Saved"));
    } finally {
      set((previous) => ({ ...previous, clientSecret: "" }));
      write.reset();
    }
  };
  const redirect = status.googleRedirectUri;
  const matchesPortal = redirect === window.location.origin + routeFor("mail");
  const saved = status.googleClientSecretSet;
  return (
    <>
      <Card>
        <CardHeader>
          <CardTitle>Google OAuth</CardTitle>
          {saved && !dirty && <Badge variant="success">{t("Saved")}</Badge>}
        </CardHeader>
        <CardContent className="grid min-w-0 gap-4 text-sm [overflow-wrap:anywhere]">
          <p>
            <bdi className="font-medium">{currentTenant?.name}</bdi> ·{" "}
            {t("Only you can use these settings in this workspace.")}
          </p>
          <Guide initial={!saved}>
            <li>
              {t(
                "Enable the Gmail API in Google Cloud. Configure consent and add your account if the app is in testing.",
              )}{" "}
              <Resource href="https://console.cloud.google.com/apis/library/gmail.googleapis.com">
                Gmail API
              </Resource>
              {" · "}
              <Resource href="https://console.cloud.google.com/auth/overview">
                Google Auth Platform
              </Resource>
            </li>
            <li>
              {t(redirectHelp)}{" "}
              <Resource href="https://console.cloud.google.com/auth/clients">
                Google OAuth
              </Resource>
            </li>
            <li>
              {t(
                "Save the client ID and secret here, then sign in with Google.",
              )}
            </li>
          </Guide>
          {redirect && (
            <CopyUrl label="Redirect URI" hint={redirectHelp} url={redirect} />
          )}
          {!matchesPortal && (
            <p role="alert" className="font-medium text-destructive">
              {t("Ask your administrator to check the Portal redirect URI.")}
            </p>
          )}
          <form
            className="grid min-w-0 gap-4"
            autoComplete="off"
            onSubmit={(event) => {
              event.preventDefault();
              if (!replace) void save().catch(() => {});
            }}
          >
            <div className="grid min-w-0 gap-4 sm:grid-cols-2">
              <Field label="Client ID" hint={redirectHelp}>
                <Input
                  {...input("clientId")}
                  required
                  maxLength={512}
                  placeholder="123-xyz.apps.googleusercontent.com"
                />
              </Field>
              <Field
                label="Client secret"
                hint="Credentials are encrypted at rest and are never returned by the API."
              >
                <Input
                  {...input("clientSecret")}
                  type="password"
                  required={!keepSecret}
                  maxLength={512}
                  placeholder={keepSecret ? "••••••••" : "GOCSPX-…"}
                />
              </Field>
            </div>
            {keepSecret && (
              <p className="-mt-2 text-muted-foreground">
                {t("Leave blank to keep the saved secret.")}
              </p>
            )}
            {invalidClient && dirty && <p role="status">{t(clientHelp)}</p>}
            <Field label="Public API URL" hint={originHelp}>
              <Input
                {...input("pushOrigin")}
                type="url"
                maxLength={1024}
                placeholder="https://public.example.org"
                aria-invalid={invalidOrigin}
              />
            </Field>
            <p
              role="status"
              className={
                invalidOrigin ? "text-destructive" : "text-muted-foreground"
              }
            >
              {t(
                invalidOrigin
                  ? "Use a public HTTPS base URL without the push route, credentials, query or fragment."
                  : originHelp,
              )}
            </p>
            <div className="flex flex-wrap gap-2">
              {replace ? (
                <ConfirmAction
                  title="Replace connection?"
                  description="Changing the client ID disconnects Gmail and resets notifications in this workspace."
                  confirmLabel="Save"
                  isPending={write.isPending}
                  onConfirm={save}
                  trigger={
                    <Button type="button" disabled={disabled}>
                      {t("Save")}
                    </Button>
                  }
                />
              ) : (
                <Button
                  variant={saved ? "outline" : "primary"}
                  disabled={disabled}
                  type="submit"
                >
                  <KeyRound /> {t(write.isPending ? "Pending" : "Save")}
                </Button>
              )}
              {dirty && (
                <Button
                  variant="ghost"
                  disabled={write.isPending}
                  type="button"
                  onClick={() => set(initial)}
                >
                  {t("Cancel")}
                </Button>
              )}
              {status.googleClientId && (
                <ConfirmAction
                  title="Remove settings"
                  description="This removes your Google credentials, Gmail connection and notifications in this workspace."
                  confirmLabel="Remove settings"
                  isPending={write.isPending}
                  trigger={
                    <Button
                      type="button"
                      variant="ghost"
                      disabled={write.isPending}
                    >
                      {t("Remove settings")}
                    </Button>
                  }
                  onConfirm={() =>
                    write.mutateAsync({
                      method: "DELETE",
                      path: "/mail/google",
                    })
                  }
                />
              )}
            </div>
          </form>
        </CardContent>
      </Card>
      {saved && (
        <fieldset
          className="min-w-0 space-y-5 lg:space-y-7.5"
          disabled={dirty || write.isPending}
        >
          {children}
        </fieldset>
      )}
    </>
  );
}
