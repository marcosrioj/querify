import { useState } from "react";
import { Clipboard, ShieldCheck } from "lucide-react";
import { toast } from "sonner";
import { IntegrationLayout } from "@/domains/integrations/connections";
import { RuntimeEnv } from "@/platform/runtime/env";
import { useTenant } from "@/platform/tenant/use-tenant";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import {
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  Checkbox,
  Label,
} from "@/shared/ui";

const scopes: Record<string, string[]> = {
  Base: ["knowledge:read", "knowledge:write"],
  Planning: ["planning:read", "planning:write"],
  Gmail: ["mail:read", "mail:send", "mail:write"],
  Activity: ["activity:read", "activity:write"],
  Tenant: ["tenant:read"],
};

export function McpPage() {
  const { t } = usePortalI18n();
  const { currentTenantId } = useTenant();
  const [selection, set] = useState(["knowledge:read", "planning:read"]);
  const endpoint = RuntimeEnv.mcpUrl;
  const config = JSON.stringify(
    {
      mcpServers: {
        querify: { url: endpoint, headers: { "X-Tenant-Id": currentTenantId } },
      },
    },
    null,
    2,
  );
  const copy = async (text: string) => {
    try {
      await navigator.clipboard.writeText(text);
      toast.success(t("Copied"));
    } catch {
      toast.error(t("Request failed."));
    }
  };
  return (
    <IntegrationLayout provider="mcp">
      <Card>
        <CardHeader>
          <CardTitle>
            <ShieldCheck className="inline size-4 text-primary" /> OAuth 2.1 ·
            Auth0
          </CardTitle>
        </CardHeader>
        <CardContent className="grid min-w-0 gap-4 text-sm">
          <p>
            {t(
              "Register the client in Auth0. Use PKCE and sign in through your MCP client.",
            )}
          </p>
          <span>
            {t("Audience")} · <code className="break-all">{endpoint}</code>
          </span>
          <pre className="max-w-full overflow-x-auto rounded-md bg-muted p-4 text-xs">
            <code>{config}</code>
          </pre>
          <Button variant="outline" onClick={() => void copy(config)}>
            <Clipboard />
            {t("Copy client config")}
          </Button>
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>{t("Scope")}</CardTitle>
        </CardHeader>
        <CardContent className="grid min-w-0 gap-4">
          <p className="text-sm text-muted-foreground">
            {t("Write tools disabled by default")}
          </p>
          {Object.entries(scopes).map(([name, options]) => (
            <fieldset key={name} className="flex flex-wrap gap-x-5 gap-y-2">
              <legend className="mb-2 text-sm font-medium">{t(name)}</legend>
              {options.map((scope) => (
                <Label key={scope} className="flex items-center gap-2">
                  <Checkbox
                    checked={selection.includes(scope)}
                    onCheckedChange={(checked) =>
                      set(
                        checked
                          ? [...selection, scope]
                          : selection.filter((x) => x !== scope),
                      )
                    }
                  />
                  <code className="text-xs">{scope}</code>
                </Label>
              ))}
            </fieldset>
          ))}
          <code className="break-all rounded-md bg-muted p-3 text-sm">
            {selection.join(" ")}
          </code>
          <Button
            disabled={!selection.length}
            variant="outline"
            onClick={() => void copy(selection.join(" "))}
          >
            <Clipboard />
            {t("Copy")} · {t("Scope")}
          </Button>
        </CardContent>
      </Card>
    </IntegrationLayout>
  );
}
