import { useState } from "react";
import { Copy, ExternalLink, ShieldCheck } from "lucide-react";
import { toast } from "sonner";
import { IntegrationLayout } from "@/domains/integrations/connections";
import { Choice, Field } from "@/domains/modules/controls";
import { RuntimeEnv } from "@/platform/runtime/env";
import { useTenant } from "@/platform/tenant/use-tenant";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import {
  Button,
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardHeading,
  CardTitle,
  Checkbox,
  ContextHint,
  DetailPageSkeleton,
  Label,
} from "@/shared/ui";
import {
  clientConfig,
  clients,
  guides,
  supportsWorkspaceUrl,
  type McpClient,
} from "./client-config";

const scopes = {
  Base: ["knowledge:read", "knowledge:write"],
  Planning: ["planning:read", "planning:write"],
  Gmail: ["mail:read", "mail:send", "mail:write"],
  Activity: ["activity:read", "activity:write"],
  Tenant: ["tenant:read"],
};

function CopyButton({
  value,
  label,
  compact,
  primary,
}: {
  value: string;
  label: string;
  compact?: boolean;
  primary?: boolean;
}) {
  const { t } = usePortalI18n();
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(value);
      toast.success(t("Copied"));
    } catch {
      toast.error(t("Request failed."));
    }
  };
  return (
    <Button
      variant={primary ? "primary" : "outline"}
      size={compact ? "icon" : "md"}
      aria-label={t(label)}
      title={t(label)}
      className="h-auto min-h-11 whitespace-normal py-2 max-sm:min-w-11 sm:min-h-9"
      disabled={!value}
      onClick={copy}
    >
      <Copy aria-hidden="true" />
      {!compact && t(label)}
    </Button>
  );
}

function ConnectionAddresses({
  url,
  audience,
}: {
  url: string;
  audience: string;
}) {
  const { t } = usePortalI18n();
  return (
    <dl className="grid min-w-0 divide-y divide-border/60 rounded-lg bg-muted/60 px-3">
      {[
        { name: "Server URL", value: url, action: "Copy server URL" },
        { name: "Audience", value: audience, action: "Copy audience" },
      ].map(({ name, value, action }) => (
        <div
          key={name}
          className="grid min-w-0 grid-cols-[minmax(0,1fr)_auto] items-center gap-x-3 gap-y-1 py-3"
        >
          <dt className="flex items-center gap-1 font-medium">
            {t(name)}
            {name === "Audience" && (
              <ContextHint content="The OAuth audience stays the same for all workspaces." />
            )}
          </dt>
          <dd
            className="col-start-1 select-all font-mono text-xs leading-5"
            dir="ltr"
          >
            {value}
          </dd>
          <dd className="col-start-2 row-span-2 row-start-1">
            <CopyButton value={value} label={action} compact />
          </dd>
        </div>
      ))}
    </dl>
  );
}

function SetupSteps({ client, url }: { client: McpClient; url: string }) {
  const { t } = usePortalI18n();
  const instructions = {
    generic:
      "Merge this entry into your client configuration and set up OAuth separately.",
    dotnet:
      "Use these transport options with your registered redirect URI and browser sign-in handler.",
    copilot:
      "Add the server to ~/.copilot/mcp-config.json. In VS Code, select Authenticate for this server.",
    claude:
      "Run the command in your terminal, then open /mcp in Claude Code to sign in.",
    codex:
      "Merge these settings into ~/.codex/config.toml and run codex mcp login querify.",
  };
  return (
    <ol className="list-decimal space-y-2 ps-5 leading-5 marker:font-semibold marker:text-primary">
      {client !== "generic" && (
        <li>
          {t(
            "Ask your administrator to register the exact callback URL in Auth0. Replace CLIENT_ID with your public client ID.",
          )}
          {client === "claude" && (
            <p>
              {t(
                "Register http://localhost:8080/callback or change the port to match your registered callback.",
              )}
            </p>
          )}
          {client === "codex" && (
            <>
              <p>
                {t(
                  "Use the callback URL shown by codex mcp add when registering your client.",
                )}
              </p>
              <code className="mt-1 block select-all text-xs" dir="ltr">
                codex mcp add querify --url {url} --oauth-client-id CLIENT_ID
              </code>
            </>
          )}
        </li>
      )}
      <li>{t(instructions[client])}</li>
      <li>
        {client === "generic"
          ? t(
              "Register the client in Auth0. Use PKCE and sign in through your MCP client.",
            )
          : t(
              "Sign in with your Querify account using PKCE. Review the requested permissions before granting access.",
            )}
      </li>
    </ol>
  );
}

function ScopePicker({
  selection,
  setSelection,
  separate,
}: {
  selection: string[];
  setSelection: (scopes: string[]) => void;
  separate: boolean;
}) {
  const { t } = usePortalI18n();
  return (
    <div className="min-w-0 border-t border-border/60 pt-2">
      <details>
        <summary className="cursor-pointer py-3 font-medium">
          {t("Requested scopes")}
          <code
            className="ms-3 text-xs font-normal text-muted-foreground"
            dir="ltr"
          >
            {selection.join(" ")}
          </code>
        </summary>
        <p className="mb-3 text-muted-foreground">
          {t("Write tools disabled by default")}
        </p>
        <div className="grid min-w-0 gap-3 sm:grid-cols-2">
          {Object.entries(scopes).map(([name, options]) => (
            <fieldset key={name} className="flex min-w-0 flex-wrap gap-x-4">
              <legend className="font-medium">{t(name)}</legend>
              {options.map((scope) => (
                <Label
                  key={scope}
                  className="flex min-h-11 cursor-pointer items-center gap-2"
                >
                  <Checkbox
                    checked={selection.includes(scope)}
                    onCheckedChange={(checked) =>
                      setSelection(
                        checked === true
                          ? [...selection, scope]
                          : selection.filter((value) => value !== scope),
                      )
                    }
                  />
                  <code dir="ltr" className="text-xs">
                    {scope}
                  </code>
                </Label>
              ))}
            </fieldset>
          ))}
        </div>
        <div className="my-3 flex flex-wrap items-center gap-2">
          <CopyButton label="Copy scopes" value={selection.join(" ")} />
          {separate && (
            <p>
              {t("Set these scopes separately if your client supports it.")}
            </p>
          )}
        </div>
      </details>
      {!selection.length && (
        <p role="alert" className="mb-2 font-medium text-destructive">
          {t("Select at least one scope.")}
        </p>
      )}
      <p className="text-muted-foreground">
        {t(
          "This selection prepares a request. Access still depends on consent and active workspace membership.",
        )}
      </p>
    </div>
  );
}

type ClientSettings = { client: McpClient; useHeader: boolean };

function WorkspaceSetup({
  settings: { client, useHeader },
  onChange,
}: {
  settings: ClientSettings;
  onChange: (value: ClientSettings) => void;
}) {
  const { t } = usePortalI18n();
  const { currentTenant } = useTenant();
  const [selection, setSelection] = useState([
    "knowledge:read",
    "planning:read",
  ]);
  if (!currentTenant) return <DetailPageSkeleton />;
  const config = clientConfig(
    RuntimeEnv.mcpUrl,
    currentTenant.id,
    client,
    useHeader,
    selection,
  );
  if (!config)
    return (
      <Card>
        <CardContent role="alert" className="text-sm">
          {t(
            "Ask your administrator to configure an HTTPS MCP URL ending in /api/mcp. HTTP is only allowed on loopback.",
          )}
        </CardContent>
      </Card>
    );

  return (
    <>
      <Card className="[overflow-wrap:anywhere]">
        <CardHeader>
          <CardHeading>
            <CardTitle>
              {t("Workspace")} · <bdi>{currentTenant.name}</bdi>
            </CardTitle>
            <CardDescription>
              {t("Copy the configuration again when you switch workspaces.")}
            </CardDescription>
          </CardHeading>
          <span className="inline-flex shrink-0 items-center gap-1.5 text-xs font-medium text-muted-foreground">
            <ShieldCheck className="size-4 text-primary" aria-hidden="true" />{" "}
            OAuth 2.1 · Auth0
          </span>
        </CardHeader>
        <CardContent className="grid min-w-0 gap-4 text-sm">
          <div className="grid min-w-0 gap-4 sm:grid-cols-2">
            <Field
              label="MCP client"
              hint="Choose the app that will connect to Querify."
            >
              <Choice
                label="MCP client"
                value={client}
                options={clients}
                onChange={(value) =>
                  onChange({ client: value as McpClient, useHeader: false })
                }
              />
            </Field>
            <Field
              label="Workspace routing"
              hint="Choose how your client identifies this workspace."
            >
              <Choice
                label="Workspace routing"
                value={config.header ? "header" : "url"}
                options={{ url: "Workspace URL", header: "Workspace header" }}
                disabled={!supportsWorkspaceUrl(client)}
                onChange={(value) =>
                  onChange({ client, useHeader: value === "header" })
                }
              />
            </Field>
          </div>
          <ConnectionAddresses url={config.url} audience={config.audience} />
          <p className="text-muted-foreground">
            {config.header
              ? t(
                  "Send X-Tenant-Id with every request. The resource and audience both match the server URL.",
                )
              : t(
                  "This URL requires a separate OAuth audience. If your client only sends resource, use the workspace header.",
                )}
          </p>
          <ScopePicker
            selection={selection}
            setSelection={setSelection}
            separate={client === "generic" || client === "copilot"}
          />
        </CardContent>
      </Card>
      <Card className="[overflow-wrap:anywhere]">
        <CardHeader className="md:items-center">
          <CardTitle>
            {t("Client setup")} · {t(clients[client])}
          </CardTitle>
          <a
            href={guides[client]}
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex items-center gap-1 text-sm font-medium text-primary underline-offset-4 hover:underline"
          >
            {t("Client guide")}
            <ExternalLink className="size-4" aria-hidden="true" />
          </a>
        </CardHeader>
        <CardContent className="grid min-w-0 gap-4 text-sm">
          <SetupSteps client={client} url={config.url} />
          {config.text && (
            <pre
              className="min-w-0 select-all rounded-lg bg-muted/60 p-3 text-xs leading-5 whitespace-pre-wrap"
              dir="ltr"
            >
              <code>{config.text}</code>
            </pre>
          )}
          <div className="flex flex-wrap">
            <CopyButton
              label="Copy client config"
              value={config.text}
              primary
            />
          </div>
          <details className="border-t border-border/60 pt-2">
            <summary className="cursor-pointer py-3 font-medium">
              {t("Verify access")}
            </summary>
            <ul className="list-disc space-y-2 ps-5 text-muted-foreground">
              <li>
                {t(
                  "With knowledge:read, run qna_list_spaces and check that the spaces belong to this workspace.",
                )}
              </li>
              <li>{t("401 — Check the audience and sign in again.")}</li>
              <li>
                {t(
                  "403 — Check your workspace membership, granted scopes and request origin.",
                )}
              </li>
            </ul>
          </details>
        </CardContent>
      </Card>
    </>
  );
}

export function McpPage() {
  // Keep the client across workspace changes. IntegrationLayout remounts
  // the scope picker with read-only defaults for each workspace.
  const [settings, setSettings] = useState<ClientSettings>({
    client: "generic",
    useHeader: false,
  });
  return (
    <IntegrationLayout provider="mcp">
      <WorkspaceSetup settings={settings} onChange={setSettings} />
    </IntegrationLayout>
  );
}
