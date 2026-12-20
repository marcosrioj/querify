import { useRef, useState } from "react";
import { Link } from "react-router-dom";
import { Bell, Copy, RefreshCw } from "lucide-react";
import { toast } from "sonner";
import { useModuleQuery, useModuleWrite } from "@/domains/modules/query-keys";
import { Field, QueryState } from "@/domains/modules/controls";
import { usePortalTimeZone } from "@/domains/settings/settings-hooks";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import {
  formatNumericDateTimeInTimeZone,
  getTimeZoneOptions,
} from "@/shared/lib/time-zone";
import {
  Badge,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  ConfirmAction,
  Input,
  ListResultSummary,
  SearchSelect,
  Switch,
} from "@/shared/ui";
import { useTenant } from "@/platform/tenant/use-tenant";
import { Connect, Disconnect, IntegrationLayout } from "./connections";
import { aiLabels } from "./types";
import { awaitingPush, pushPollInterval } from "./push";
import type { AiStatus, MailStatus, MailSettings } from "./types";
import type { TaskPage } from "@/domains/planning/types";

const zones = getTimeZoneOptions();

function PushEndpoint({ status }: { status: MailStatus }) {
  const { currentTenant } = useTenant();
  const { t } = usePortalI18n();
  const input = useRef<HTMLInputElement>(null);
  const url = status.pushEndpoint;
  if (!url)
    return (
      <p className="text-sm text-muted-foreground [overflow-wrap:anywhere]">
        {status.connected
          ? t(
              "Set a public HTTPS address for Integrations__Google__PushOrigin to receive notifications.",
            )
          : t("Connect Gmail to get the push URL.")}
      </p>
    );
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
    <div className="grid min-w-0 gap-2 text-sm">
      <p className="break-words [overflow-wrap:anywhere]">
        {currentTenant?.name} · <bdi>{status.email}</bdi>
      </p>
      {status.pushEndpointChanged && (
        <p role="alert" className="font-medium">
          {t(
            "The URL changed. Update the endpoint and audience in Pub/Sub, save here, then renew notifications.",
          )}
        </p>
      )}
      <div className="grid min-w-0 gap-2 sm:grid-cols-[minmax(0,1fr)_auto] sm:items-end">
        <Field label="Push endpoint" hint="Google Cloud Pub/Sub">
          <Input
            ref={input}
            readOnly
            dir="ltr"
            value={url}
            onFocus={(e) => e.target.select()}
          />
        </Field>
        <Button variant="outline" onClick={copy}>
          <Copy />
          {t("Copy")}
        </Button>
      </div>
      <p>
        {t(
          "Use this URL for both the push endpoint and the OIDC audience in Google Cloud Pub/Sub.",
        )}
      </p>
      <p className="text-muted-foreground">
        {t(
          "For the same mailbox, use one topic and a separate subscription for each workspace. Sorting in multiple workspaces may duplicate charges.",
        )}
      </p>
    </div>
  );
}

function Settings({ status }: { status: MailStatus }) {
  const { t } = usePortalI18n();
  const zone = usePortalTimeZone();
  const { data: ai } = useModuleQuery<AiStatus>("integrations", "/openai");
  const lists = useModuleQuery<TaskPage>("planning", "/tasks", { pageSize: 1 });
  const [draft, set] = useState<MailSettings>({
    topic: status.topic,
    subscription: status.subscription,
    serviceAccount: status.serviceAccount,
    triageEnabled: status.triageEnabled,
    taskListId: status.taskListId || "inbox",
    zone: status.zone || zone,
  });
  const provided = [
    draft.topic,
    draft.subscription,
    draft.serviceAccount,
  ].filter(Boolean).length;
  const partial = provided > 0 && provided < 3;
  const dirty =
    draft.topic !== status.topic ||
    draft.serviceAccount !== status.serviceAccount ||
    draft.subscription !== status.subscription ||
    draft.triageEnabled !== status.triageEnabled ||
    draft.taskListId !== (status.taskListId || "inbox") ||
    draft.zone !== (status.zone || zone);
  const edit = useModuleWrite("integrations");
  const text = (field: "topic" | "subscription" | "serviceAccount") => ({
    value: draft[field] ?? "",
    dir: "ltr",
    spellCheck: false,
    onChange: (e: React.ChangeEvent<HTMLInputElement>) =>
      set({ ...draft, [field]: e.target.value.trim() || null }),
  });
  const save = async () => {
    await edit.mutateAsync({
      method: "PUT",
      path: "/mail/settings",
      body: draft,
    });
    toast.success(t("Saved"));
  };
  const cannotSave =
    edit.isPending ||
    partial ||
    (provided > 0 && !status.connected) ||
    (draft.triageEnabled && !status.triageEnabled && !ai?.ready);
  return (
    <>
      <Card>
        <CardHeader>
          <CardTitle>Google Cloud Pub/Sub</CardTitle>
        </CardHeader>
        <CardContent className="grid min-w-0 gap-4">
          <PushEndpoint status={status} />
          <Field label="Topic" hint="Google Cloud Pub/Sub">
            <Input {...text("topic")} placeholder="projects/…/topics/…" />
          </Field>
          <Field label="Subscription" hint="Google Cloud Pub/Sub">
            <Input
              {...text("subscription")}
              placeholder="projects/…/subscriptions/…"
            />
          </Field>
          <Field label="Service account" hint="Google Cloud Pub/Sub">
            <Input
              type="email"
              {...text("serviceAccount")}
              placeholder="…@….iam.gserviceaccount.com"
            />
          </Field>
          {partial && (
            <p className="text-sm text-muted-foreground" role="status">
              {t(
                "Enter the topic, subscription and service account together, or clear all three.",
              )}
            </p>
          )}
          <div className="grid gap-3 sm:grid-cols-2">
            <Field label="List" hint="Tasks">
              <SearchSelect
                value={draft.taskListId ?? "inbox"}
                options={(lists.data?.lists ?? []).map((list) => ({
                  label: list.id === "inbox" ? t("Inbox") : list.title,
                  value: list.id,
                }))}
                loading={lists.isLoading}
                onValueChange={(taskListId) => set({ ...draft, taskListId })}
              />
            </Field>
            <Field label="Time zone" hint="Events">
              <SearchSelect
                options={zones}
                value={draft.zone}
                onValueChange={(zone) => set({ ...draft, zone })}
              />
            </Field>
          </div>
          <Field label="Sort incoming mail" hint="Tasks and events">
            <Switch
              disabled={!draft.triageEnabled && !ai?.ready}
              checked={draft.triageEnabled}
              onCheckedChange={(triageEnabled) =>
                set({ ...draft, triageEnabled })
              }
            />
          </Field>
          <p className="text-sm text-muted-foreground">
            {t(
              "OpenAI reads incoming mail and creates tasks and events. Usage may incur charges.",
            )}{" "}
            <Link
              className="text-primary underline"
              to="/app/integrations/openai"
            >
              {ai?.ready && ai.provider
                ? aiLabels[ai.provider]
                : t("Choose a connection for this workspace.")}
            </Link>
          </p>
          {draft.triageEnabled ? (
            <ConfirmAction
              variant="primary"
              title="Sort incoming mail"
              description="OpenAI reads incoming mail and creates tasks and events. Usage may incur charges."
              confirmLabel="Save"
              isPending={edit.isPending}
              trigger={<Button disabled={cannotSave}>{t("Save")}</Button>}
              onConfirm={save}
            />
          ) : (
            <Button
              disabled={cannotSave}
              onClick={() => void save().catch(() => {})}
            >
              {t(edit.isPending ? "Pending" : "Save")}
            </Button>
          )}
        </CardContent>
      </Card>
      <Watch status={status} dirty={dirty || edit.isPending} />
    </>
  );
}

function Watch({ status, dirty }: { status: MailStatus; dirty: boolean }) {
  const { t } = usePortalI18n();
  const zone = usePortalTimeZone();
  const write = useModuleWrite("integrations");
  const pending = awaitingPush(status);
  const time = (value?: string | null) =>
    value ? formatNumericDateTimeInTimeZone(value, zone) : t("Not available");
  return (
    <Card>
      <CardHeader>
        <CardTitle>{t("Notifications")}</CardTitle>
        <Badge variant={status.watching ? "success" : "secondary"}>
          {t(status.watching ? "Active" : "Off")}
        </Badge>
      </CardHeader>
      <CardContent className="grid min-w-0 gap-4 text-sm">
        <p className="text-muted-foreground">
          {dirty
            ? t("Save changes before testing delivery.")
            : t(
                "Save settings, then start or renew notifications to test delivery.",
              )}
        </p>
        <div className="flex flex-wrap gap-2">
          <ConfirmAction
            title={status.watching ? "Renew" : "Listen"}
            variant="primary"
            description={
              status.triageEnabled
                ? "OpenAI reads incoming mail and creates tasks and events. Usage may incur charges."
                : "Google Cloud Pub/Sub"
            }
            confirmLabel={status.watching ? "Renew" : "Listen"}
            trigger={
              <Button
                disabled={dirty || !status.pushConfigured || !status.connected}
              >
                <Bell />
                {t(status.watching ? "Renew" : "Listen")}
              </Button>
            }
            isPending={write.isPending}
            onConfirm={() =>
              write.mutateAsync({ method: "POST", path: "/mail/watch" })
            }
          />
          {status.watching && (
            <ConfirmAction
              title="Stop"
              description="Google Cloud Pub/Sub"
              confirmLabel="Stop"
              trigger={<Button variant="outline">{t("Stop")}</Button>}
              isPending={write.isPending}
              onConfirm={() =>
                write.mutateAsync({ method: "DELETE", path: "/mail/watch" })
              }
            />
          )}
        </div>
        <div className="grid gap-2" role="status">
          <div className="flex flex-wrap items-center gap-2">
            {t("Last verified push")} · {time(status.lastPushUtc)}
            {status.verificationRequestedUtc && (
              <Badge variant={pending ? "warning" : "success"}>
                {t(pending ? "Pending" : "Verified")}
              </Badge>
            )}
          </div>
          {pending && (
            <p>
              {t(
                "Waiting for Gmail. Check the endpoint, audience and service account in Pub/Sub.",
              )}
            </p>
          )}
        </div>
        {status.watching && (
          <p>
            {t("Effective until")} · {time(status.watchExpiresUtc)}
          </p>
        )}
        <p>
          {t("Last sync")} · {time(status.lastSyncUtc)}
        </p>
        <ListResultSummary
          items={[
            { label: "Total", value: status.lastChecked },
            { label: "Filtered", value: status.lastSkipped },
            { label: "Ignored", value: status.lastIgnored },
            { label: "Created", value: status.lastCreated, tone: "success" },
            { label: "Failed", value: status.lastFailed, tone: "warning" },
          ]}
        />
        {status.lastError && (
          <code className="break-all" role="alert">
            {status.lastError}
          </code>
        )}
        {status.failures.map((error) => (
          <a
            key={error.messageId + error.failedUtc}
            className="break-all text-primary underline"
            href={
              "https://mail.google.com/mail/?authuser=" +
              encodeURIComponent(status.email ?? "") +
              "#all/" +
              encodeURIComponent(error.messageId)
            }
            target="_blank"
            rel="noreferrer"
          >
            {time(error.failedUtc)} · {error.code} ↗
          </a>
        ))}
      </CardContent>
    </Card>
  );
}

export function Gmail() {
  const { t } = usePortalI18n();
  const query = useModuleQuery<MailStatus>(
    "integrations",
    "/mail",
    undefined,
    true,
    pushPollInterval,
  );
  const status = query.data;
  return (
    <IntegrationLayout provider="mail">
      {!status ? (
        <QueryState query={query} />
      ) : (
        <>
          <Card>
            <CardHeader>
              <CardTitle>Gmail</CardTitle>
              <Badge variant={status.connected ? "success" : "secondary"}>
                {t(status.connected ? "Connected" : "Disconnected")}
              </Badge>
            </CardHeader>
            <CardContent className="space-y-3 text-sm">
              {status.email && (
                <p className="break-all">
                  {status.email} ·{" "}
                  {status.canModify ? "gmail.modify" : "gmail.readonly"}
                </p>
              )}
              <div className="flex flex-wrap gap-2">
                <Connect provider="mail" />
                {status.connected && (
                  <Disconnect path="/mail" label={status.email ?? "Gmail"} />
                )}
                <Button
                  variant="outline"
                  aria-label={t("Refresh")}
                  onClick={() => void query.refetch()}
                  disabled={query.isFetching}
                >
                  <RefreshCw
                    className={query.isFetching ? "animate-spin" : ""}
                  />
                </Button>
              </div>
            </CardContent>
          </Card>
          <Settings
            key={JSON.stringify([
              status.email,
              status.pushEndpoint,
              status.topic,
              status.subscription,
              status.serviceAccount,
              status.taskListId,
              status.zone,
              status.triageEnabled,
            ])}
            status={status}
          />
        </>
      )}
    </IntegrationLayout>
  );
}
