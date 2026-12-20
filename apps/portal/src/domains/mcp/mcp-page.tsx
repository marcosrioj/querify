import { type ReactNode, useState } from "react";
import { Copy } from "lucide-react";
import { toast } from "sonner";
import { IntegrationLayout } from "@/domains/integrations/connections";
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
import { scopeGroups, workspaceConnection } from "./workspace-connection";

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

function ConnectionField({
  name,
  value,
  action,
}: {
  name: ReactNode;
  value: string;
  action: string;
}) {
  return (
    <div className="grid min-w-0 grid-cols-[minmax(0,1fr)_auto] items-center gap-x-3 gap-y-1 py-3">
      <dt className="flex items-center gap-1 font-medium">{name}</dt>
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
  );
}

function ScopePicker() {
  const [selection, setSelection] = useState([
    "knowledge:read",
    "planning:read",
  ]);
  const { t } = usePortalI18n();
  return (
    <div className="min-w-0 border-t border-border/60 pt-2">
      <details>
        <summary className="cursor-pointer py-3 font-medium">
          {t("Access")}{" "}
          <span className="ms-3 text-xs font-normal text-muted-foreground">
            {selection.every((scope) => scope.endsWith(":read")) ? (
              Object.entries(scopeGroups)
                .filter(([, permissions]) =>
                  permissions.some((scope) => selection.includes(scope)),
                )
                .map(([name]) => t(name))
                .join(" · ")
            ) : (
              <bdi dir="ltr">{selection.join(" ")}</bdi>
            )}
          </span>
        </summary>
        <p className="mb-3 text-muted-foreground">
          {t("Requested scopes")} · {t("Write tools disabled by default")}
        </p>
        <div className="grid min-w-0 gap-3 sm:grid-cols-2">
          {Object.entries(scopeGroups).map(([name, options]) => (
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
          <p className="text-muted-foreground">
            {t("Set these scopes separately if your client supports it.")}
          </p>
        </div>
      </details>
      {!selection.length && (
        <p role="alert" className="mb-2 font-medium text-destructive">
          {t("Select at least one scope.")}
        </p>
      )}
    </div>
  );
}

function WorkspaceSetup() {
  const { t } = usePortalI18n();
  const { currentTenant } = useTenant();
  if (!currentTenant) return <DetailPageSkeleton />;
  const connection = workspaceConnection(RuntimeEnv.mcpUrl, currentTenant.id);
  if (!connection)
    return (
      <Card>
        <CardContent role="alert" className="text-sm">
          {t("MCP is unavailable. Try again later.")}
        </CardContent>
      </Card>
    );

  const { workspaceUrl, audience, workspaceId } = connection;
  return (
    <Card className="[overflow-wrap:anywhere]">
      <CardHeader>
        <CardHeading>
          <CardTitle>
            {t("Workspace")} · <bdi>{currentTenant.name}</bdi>
          </CardTitle>
          <CardDescription>
            {t(
              "When you switch workspaces, update the connection in your app and reconnect.",
            )}
          </CardDescription>
        </CardHeading>
      </CardHeader>
      <CardContent className="grid min-w-0 gap-3 text-sm">
        <div className="flex min-w-0 flex-wrap items-center gap-3 rounded-lg bg-muted/60 p-3">
          <div className="grid min-w-0 flex-1 basis-64 gap-1">
            <h3 className="font-medium">{t("Workspace URL")}</h3>
            <code className="select-all text-xs leading-5" dir="ltr">
              {workspaceUrl}
            </code>
          </div>
          <CopyButton value={workspaceUrl} label="Copy workspace URL" primary />
        </div>
        <ol className="list-decimal space-y-2 ps-5 py-2 leading-5 marker:font-semibold marker:text-primary">
          <li>{t("Add this URL as an HTTP MCP server in your app.")}</li>
          <li>
            {t(
              "Sign in to Querify and review the permissions before you allow access.",
            )}
          </li>
        </ol>
        <details className="min-w-0 border-t border-border/60 pt-2">
          <summary className="cursor-pointer py-3 font-medium">
            {t("Workspace header")}{" "}
            <code
              className="ms-3 text-xs font-normal text-muted-foreground"
              dir="ltr"
            >
              X-Tenant-Id
            </code>
          </summary>
          <p className="mb-3 text-muted-foreground">
            {t(
              "This URL requires a separate OAuth audience. If your client only sends resource, use the workspace header.",
            )}
          </p>
          <dl className="grid min-w-0 divide-y divide-border/60 rounded-lg bg-muted/60 px-3">
            <ConnectionField
              name={
                <>
                  {t("Server URL")} · {t("Audience")}{" "}
                  <ContextHint content="The OAuth audience stays the same for all workspaces." />
                </>
              }
              value={audience}
              action="Copy server URL"
            />
            <ConnectionField
              name={<bdi>X-Tenant-Id</bdi>}
              value={workspaceId}
              action="Copy workspace ID"
            />
          </dl>
          <p className="mt-3 text-muted-foreground">
            {t(
              "Send X-Tenant-Id with every request. The resource and audience both match the server URL.",
            )}
          </p>
        </details>
        <ScopePicker />
        <details className="border-t border-border/60 pt-2">
          <summary className="cursor-pointer py-3 font-medium">
            {t("Verify access")}
          </summary>
          <ul className="list-disc space-y-2 ps-5 text-muted-foreground">
            <li>
              {t(
                "Check that qna_list_spaces or tasks_list shows data from this workspace.",
              )}
            </li>
            <li>{t("401 — Sign in again from your app.")}</li>
            <li>
              {t(
                "403 — Check your workspace access and the permissions you granted.",
              )}
            </li>
          </ul>
        </details>
      </CardContent>
    </Card>
  );
}

export function McpPage() {
  return (
    <IntegrationLayout provider="mcp">
      <WorkspaceSetup />
    </IntegrationLayout>
  );
}
