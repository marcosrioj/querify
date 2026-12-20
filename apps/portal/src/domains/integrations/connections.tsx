import { useEffect, useState, type PropsWithChildren } from "react";
import { Link2, Copy, LogOut } from "lucide-react";
import { toast } from "sonner";
import { useTenant } from "@/platform/tenant/use-tenant";
import { useModuleWrite } from "@/domains/modules/query-keys";
import { Field } from "@/domains/modules/controls";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { PageHeader, SettingsLayout } from "@/shared/layout/page-layouts";
import {
  Button,
  Card,
  CardContent,
  ConfirmAction,
  SearchSelect,
} from "@/shared/ui";
import { aiLabels, type AiProvider, type Provider } from "./types";
import { pathFor, redirect, routeFor, takeCallback } from "./oauth";

const items = [
  { key: "mail", label: "Gmail", href: routeFor("mail") },
  { key: "openai", label: "OpenAI", href: routeFor("openai") },
  { key: "mcp", label: "MCP", href: "/app/mcp" },
];

export function IntegrationLayout({
  provider,
  children,
}: PropsWithChildren<{ provider: Provider | "mcp" }>) {
  const { t } = usePortalI18n();
  const { currentTenantId, tenants } = useTenant();
  const { mutate, isPending } = useModuleWrite("integrations");
  useEffect(() => {
    if (!currentTenantId || provider === "mcp") return;
    const body = takeCallback(provider, currentTenantId);
    if (body === null) toast.error(t("Request failed."));
    if (body)
      mutate(
        { path: pathFor(provider) + "/callback", method: "POST", body },
        { onSuccess: () => toast.success(t("Connected")) },
      );
  }, [currentTenantId, provider, mutate, t]);
  return (
    <SettingsLayout
      key={currentTenantId}
      currentKey={provider}
      items={items}
      header={
        <PageHeader title={items.find((x) => x.key === provider)?.label} />
      }
    >
      {isPending && <p role="status">{t("Pending")}</p>}
      {children}
      {provider === "mail" && tenants.length > 1 && (
        <Card>
          <CardContent className="p-5">
            <CopyConnection provider="mail" />
          </CardContent>
        </Card>
      )}
    </SettingsLayout>
  );
}

export function Connect({ provider }: { provider: Provider }) {
  const { t } = usePortalI18n();
  const { currentTenantId } = useTenant();
  const write = useModuleWrite("integrations");
  return (
    <Button
      disabled={write.isPending}
      onClick={() =>
        write.mutate(
          { path: pathFor(provider) + "/connect", method: "POST" },
          {
            onSuccess: (result) => {
              try {
                redirect(provider, String(result), currentTenantId!);
              } catch {
                toast.error(t("Request failed."));
              }
            },
          },
        )
      }
    >
      <Link2 />
      {t(write.isPending ? "Pending" : "Sign in")} ·{" "}
      {provider === "mail" ? "Google" : "ChatGPT"}
    </Button>
  );
}

export function Disconnect({ path, label }: { path: string; label: string }) {
  const { t } = usePortalI18n();
  const write = useModuleWrite("integrations");
  return (
    <ConfirmAction
      title="Disconnect"
      description={label}
      confirmLabel="Disconnect"
      trigger={
        <Button variant="outline">
          <LogOut />
          {t("Disconnect")}
        </Button>
      }
      isPending={write.isPending}
      onConfirm={() => write.mutateAsync({ method: "DELETE", path })}
    />
  );
}

export function CopyConnection(
  props: { provider: "mail" } | { provider: "openai"; account: AiProvider },
) {
  const { t } = usePortalI18n();
  const { currentTenant, tenants } = useTenant();
  const [source, set] = useState("");
  const write = useModuleWrite("integrations");
  const available = tenants.filter((x) => x.id !== currentTenant?.id);
  if (!available.length) return null;
  const selected = available.find((x) => x.id === source);
  const title = "Copy connection";
  return (
    <div className="grid min-w-0 gap-3 sm:grid-cols-[minmax(0,1fr)_auto] sm:items-end">
      <Field
        label={title}
        hint="Credentials are encrypted at rest and are never returned by the API."
      >
        <SearchSelect
          placeholder="Select workspace"
          value={source}
          onValueChange={set}
          options={available.map((x) => ({
            value: x.id,
            label: x.name,
            description: x.slug,
          }))}
        />
      </Field>
      <ConfirmAction
        title="Replace connection?"
        variant="primary"
        confirmLabel={title}
        description={
          <span className="break-all">
            {props.provider === "mail" ? "Gmail" : aiLabels[props.account]} ·{" "}
            {selected?.name} → {currentTenant?.name}
          </span>
        }
        isPending={write.isPending}
        trigger={
          <Button variant="outline" disabled={!selected}>
            <Copy />
            {t("Copy")}
          </Button>
        }
        onConfirm={async () => {
          await write.mutateAsync({
            method: "PUT",
            path: "/" + props.provider + "/copy",
            body:
              props.provider === "openai"
                ? { sourceTenantId: source, provider: props.account }
                : { sourceTenantId: source },
          });
          set("");
          toast.success(t("Saved"));
        }}
      />
    </div>
  );
}
