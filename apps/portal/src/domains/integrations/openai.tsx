import { useState } from "react";
import { KeyRound } from "lucide-react";
import { toast } from "sonner";
import { useModuleQuery, useModuleWrite } from "@/domains/modules/query-keys";
import { Field, Choice, QueryState } from "@/domains/modules/controls";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import {
  Badge,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  Input,
  SearchSelect,
} from "@/shared/ui";
import {
  Connect,
  CopyConnection,
  Disconnect,
  IntegrationLayout,
} from "./connections";
import { aiLabels } from "./types";
import type { AiProvider, AiStatus, Model } from "./types";

function ModelSettings({
  status,
  provider,
}: {
  status: AiStatus;
  provider: AiProvider;
}) {
  const { t } = usePortalI18n();
  const saved = provider === "chatgpt" ? status.chatGpt : status.platform;
  const query = useModuleQuery<Model[]>("integrations", "/openai/models", {
    provider,
  });
  const write = useModuleWrite("integrations");
  const [model, setModel] = useState(saved.model ?? "");
  const [effort, setEffort] = useState(saved.effort ?? "");
  if (!query.data) return <QueryState query={query} />;
  const current = query.data.find((x) => x.id === model);
  const levels = current?.efforts ?? [];
  const requireEffort = provider === "chatgpt" && levels.length > 0;
  const selectedEffort = levels.includes(effort) ? effort : "";
  const active =
    status.ready &&
    status.provider === provider &&
    saved.model === model &&
    (saved.effort ?? "") === selectedEffort;
  return (
    <div className="grid min-w-0 gap-3">
      <Field label="Model" hint="OpenAI">
        <SearchSelect
          value={model}
          onValueChange={(v) => {
            setModel(v);
            setEffort("");
          }}
          options={query.data.map((x) => ({
            value: x.id,
            label: x.title,
            description: x.id,
          }))}
        />
      </Field>
      {levels.length > 0 && (
        <Field label="Reasoning" hint="Model">
          <Choice
            label="Reasoning"
            value={selectedEffort || (requireEffort ? "" : "auto")}
            onChange={(v) => setEffort(v === "auto" ? "" : v)}
            options={{
              ...(requireEffort ? {} : { auto: "Default" }),
              ...Object.fromEntries(levels.map((x) => [x, x])),
            }}
          />
        </Field>
      )}
      <Button
        disabled={
          !current ||
          active ||
          (requireEffort && !selectedEffort) ||
          write.isPending
        }
        onClick={() =>
          write.mutate(
            {
              method: "PUT",
              path: "/openai/settings",
              body: { provider, model, effort: selectedEffort || null },
            },
            { onSuccess: () => toast.success(t("Saved")) },
          )
        }
      >
        {t(write.isPending ? "Pending" : active ? "Active" : "Activate")} ·{" "}
        {aiLabels[provider]}
      </Button>
    </div>
  );
}

function PlatformKey() {
  const { t } = usePortalI18n();
  const [key, set] = useState("");
  const write = useModuleWrite("integrations");
  return (
    <form
      className="grid min-w-0 gap-3"
      onSubmit={(e) => {
        e.preventDefault();
        write.mutate(
          {
            method: "PUT",
            path: "/openai/platform/key",
            body: { key: key.trim() },
          },
          {
            onSuccess: () => toast.success(t("Saved")),
            onSettled: () => {
              set("");
              write.reset();
            },
          },
        );
      }}
    >
      <Field
        label="API key"
        hint="Credentials are encrypted at rest and are never returned by the API."
      >
        <Input
          type="password"
          disabled={write.isPending}
          required
          autoComplete="off"
          minLength={23}
          maxLength={303}
          value={key}
          onChange={(e) => set(e.target.value)}
          placeholder="sk-…"
        />
      </Field>
      <div className="flex flex-wrap gap-2">
        <Button
          type="submit"
          variant="outline"
          disabled={write.isPending || !key.trim()}
        >
          <KeyRound />
          {t(write.isPending ? "Pending" : "Save")}
        </Button>
        <Button asChild variant="ghost">
          <a
            href="https://platform.openai.com/api-keys"
            target="_blank"
            rel="noreferrer"
          >
            OpenAI Platform ↗
          </a>
        </Button>
      </div>
    </form>
  );
}

export function OpenAi() {
  const { t } = usePortalI18n();
  const query = useModuleQuery<AiStatus>(
    "integrations",
    "/openai",
    undefined,
    true,
    (data) => (data?.chatGpt.signIn === "pending" ? 2000 : false),
  );
  const status = query.data;
  return (
    <IntegrationLayout provider="openai">
      {!status ? (
        <QueryState query={query} />
      ) : (
        <>
          <p className="text-sm text-muted-foreground">
            {t(
              "ChatGPT and OpenAI Platform perform the same tasks. Activate one to use it for mail sorting. Querify never switches automatically.",
            )}
          </p>
          <div
            role="status"
            className="flex flex-wrap items-center gap-2 text-sm"
          >
            {status.provider ? (
              <>
                <Badge variant={status.ready ? "success" : "warning"}>
                  {t(status.ready ? "Ready" : "Not available")}
                </Badge>
                {aiLabels[status.provider]}
                <span className="break-all">
                  {
                    (status.provider === "platform"
                      ? status.platform
                      : status.chatGpt
                    ).model
                  }
                </span>
              </>
            ) : (
              t("Choose a connection for this workspace.")
            )}
            {status.problem &&
              status.problem !== "openai_provider_required" && (
                <code className="break-all">{status.problem}</code>
              )}
          </div>
          {(["platform", "chatgpt"] as const).map((provider) => {
            const chat = provider === "chatgpt";
            const connection = chat ? status.chatGpt : status.platform;
            const canDisconnect =
              connection.connected || (chat && status.chatGpt.linked);
            const available = !chat || status.chatGptAvailable;
            const label = aiLabels[provider];
            return (
              <Card key={provider}>
                <CardHeader>
                  <CardTitle>{label}</CardTitle>
                  <Badge
                    variant={connection.connected ? "success" : "secondary"}
                  >
                    {t(connection.connected ? "Connected" : "Disconnected")}
                  </Badge>
                </CardHeader>
                <CardContent className="min-w-0 space-y-4">
                  {chat ? (
                    <div className="flex flex-wrap items-center gap-2 text-sm [overflow-wrap:anywhere]">
                      {available ? (
                        <Connect provider="openai" />
                      ) : (
                        <p className="text-muted-foreground">
                          {t(
                            "ChatGPT sign-in requires the browser and Querify API on the same device, with local sign-in enabled.",
                          )}
                        </p>
                      )}
                      {status.chatGpt.email}
                      {status.chatGpt.signInError && (
                        <code role="alert">{status.chatGpt.signInError}</code>
                      )}
                    </div>
                  ) : (
                    <PlatformKey />
                  )}
                  {canDisconnect && (
                    <>
                      <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
                        <code>
                          {!chat && status.platform.keyHint
                            ? "••••" + status.platform.keyHint
                            : ""}
                        </code>
                        <Disconnect
                          path={
                            chat ? "/openai/chatgpt" : "/openai/platform/key"
                          }
                          label={label}
                        />
                      </div>
                      {connection.connected && available && (
                        <ModelSettings
                          key={[
                            connection.model,
                            connection.effort,
                            status.platform.keyHint,
                            status.chatGpt.email,
                          ].join("-")}
                          status={status}
                          provider={provider}
                        />
                      )}
                    </>
                  )}
                  {available && (
                    <CopyConnection provider="openai" account={provider} />
                  )}
                </CardContent>
              </Card>
            );
          })}
        </>
      )}
    </IntegrationLayout>
  );
}
