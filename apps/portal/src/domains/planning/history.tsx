import { useClampedPage } from "@/shared/lib/use-clamped-page";
import { useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { useModuleQuery, useModuleWrite } from "@/domains/modules/query-keys";
import { Field, QueryState } from "@/domains/modules/controls";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { usePortalTimeZone } from "@/domains/settings/settings-hooks";
import { formatNumericDateTimeInTimeZone } from "@/shared/lib/time-zone";
import { ListLayout, PageHeader } from "@/shared/layout/page-layouts";
import {
  Badge,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  ChildListPagination,
  Checkbox,
  Label,
  Input,
  ListFilterDisclosure,
  ListFilterSearch,
  ListFilterToolbar,
  Textarea,
} from "@/shared/ui";
import { EmptyState } from "@/shared/ui/placeholder-state";
import { parseChanges } from "./changes";
import { useDebounced } from "./hooks";
import type { Interaction, InteractionPage } from "./types";

function ChangeLog({ item }: { item: Interaction }) {
  const { t } = usePortalI18n();
  if (item.action === "delete")
    return (
      <del className="text-destructive">− {item.details || item.title}</del>
    );
  if (item.action !== "update") return item.details || t("Not provided");
  const { notes, changes } = parseChanges(item.details);
  return (
    <>
      {notes}
      {changes.map(({ label, before, after }, field) => (
        <details
          key={field}
          open={before.length + after.length < 600}
          className="py-1"
        >
          <summary className="cursor-pointer font-medium">{t(label)}</summary>
          <del className="block bg-red-500/10 text-red-800 no-underline dark:text-red-300">
            {before.split("\n").map((line, i) => (
              <span key={i} className="block">
                − {i + 1} {line}
              </span>
            ))}
          </del>
          <ins className="block bg-emerald-500/10 text-emerald-800 no-underline dark:text-emerald-300">
            {after.split("\n").map((line, i) => (
              <span key={i} className="block">
                + {i + 1} {line}
              </span>
            ))}
          </ins>
        </details>
      ))}
    </>
  );
}

function InteractionRow({
  item,
  linked,
  thread,
}: {
  item: Interaction;
  linked: boolean;
  thread: boolean;
}) {
  const { t } = usePortalI18n();
  const zone = usePortalTimeZone();
  const [details, set] = useState("");
  const write = useModuleWrite("planning");
  return (
    <details className="py-3 text-sm [overflow-wrap:anywhere]">
      <summary className="cursor-pointer rounded-md p-1 hover:bg-muted">
        <strong>{item.title} </strong>
        <span className="inline-flex flex-wrap gap-1 align-middle">
          <Badge variant="secondary">{item.source}</Badge>
          <Badge variant="outline">{item.action}</Badge>{" "}
          <Badge variant="outline">{item.status}</Badge>
        </span>
        <span className="block text-xs text-muted-foreground">
          {formatNumericDateTimeInTimeZone(item.createdUtc, zone)}
        </span>
      </summary>
      <div className="space-y-3 pt-3">
        <div className="whitespace-pre-wrap rounded-md bg-muted/50 p-3">
          <ChangeLog item={item} />
        </div>
        {!thread && (
          <Button asChild variant="outline">
            <Link
              to={
                "/app/planning/activity?interactionId=" +
                encodeURIComponent(item.parentId || item.id)
              }
            >
              {t("Notes")}
            </Link>
          </Button>
        )}
        {!linked &&
          item.action !== "delete" &&
          item.recordId &&
          ["event", "task"].includes(item.kind) && (
            <Button asChild variant="outline">
              <Link
                to={"/app/planning/" + item.kind + "s/" + item.recordId}
                state={{ from: "/app/planning/activity" }}
              >
                {t(item.kind === "task" ? "Task" : "Event")}
              </Link>
            </Button>
          )}
        <Field label="Notes" hint="Activity">
          <Textarea
            value={details}
            onChange={(e) => set(e.target.value)}
            maxLength={2000}
          />
        </Field>
        <Button
          variant="outline"
          disabled={!details.trim() || write.isPending}
          onClick={() =>
            write.mutate(
              {
                method: "POST",
                path: "/activity/" + (item.parentId || item.id) + "/notes",
                body: { details: details.trim() },
              },
              { onSuccess: () => set("") },
            )
          }
        >
          {t(write.isPending ? "Pending" : "Save")}
        </Button>
      </div>
    </details>
  );
}

export function Activity({ recordId }: { recordId?: string }) {
  const [params] = useSearchParams();
  const interactionId = recordId
    ? undefined
    : params.get("interactionId") || undefined;
  return (
    <ActivityList
      key={interactionId || recordId || "all"}
      recordId={recordId}
      interactionId={interactionId}
    />
  );
}

function ActivityList({
  recordId,
  interactionId,
}: {
  recordId?: string;
  interactionId?: string;
}) {
  const { t } = usePortalI18n();
  const [filters, set] = useState({
    changesOnly: false,
    search: "",
    source: "",
    action: "",
    status: "",
  });
  const [page, setPage] = useState(1);
  const [pageSize, setSize] = useState(recordId ? 5 : 25);
  const change = (values: typeof filters) => {
    set(values);
    setPage(1);
  };
  const count = Object.values(filters).filter(Boolean).length;
  const criteria = useDebounced(filters);
  const query = useModuleQuery<InteractionPage>("planning", "/activity", {
    recordId,
    page,
    pageSize,
    interactionId,
    ...(interactionId ? {} : criteria),
  });
  const { data } = query;
  useClampedPage({ page, pageSize, setPage }, data?.totalCount);
  const content = (
    <Card>
      <CardHeader>
        <CardTitle>{t("Activity")}</CardTitle>
      </CardHeader>
      <CardContent>
        {!data ? (
          <QueryState query={query} />
        ) : (
          <>
            {data.items.length ? (
              <div className="divide-y">
                {data.items.map((item) => (
                  <InteractionRow
                    key={item.id}
                    item={item}
                    linked={!!recordId}
                    thread={!!interactionId}
                  />
                ))}
              </div>
            ) : (
              <EmptyState title="No results found." description="Activity" />
            )}
            <ChildListPagination
              page={page}
              pageSize={pageSize}
              totalCount={data.totalCount}
              onPageChange={setPage}
              onPageSizeChange={(n) => {
                setSize(n);
                setPage(1);
              }}
            />
          </>
        )}
      </CardContent>
    </Card>
  );
  if (recordId) return content;
  if (interactionId)
    return (
      <ListLayout
        header={<PageHeader title="Notes" backTo="/app/planning/activity" />}
      >
        {content}
      </ListLayout>
    );
  return (
    <ListLayout
      header={<PageHeader title="Activity" />}
      filters={
        <ListFilterDisclosure
          isLoading={query.isFetching}
          activeFilterCount={count - Number(!!filters.search)}
          search={
            <ListFilterSearch
              activeFilterCount={count}
              isLoading={query.isFetching}
              value={filters.search}
              onChange={(search) => change({ ...filters, search })}
              placeholder="Search..."
              onClear={() =>
                change({
                  changesOnly: false,
                  search: "",
                  source: "",
                  action: "",
                  status: "",
                })
              }
            />
          }
        >
          <ListFilterToolbar className="sm:grid-cols-3">
            <Field label="Source" hint="Activity">
              <Input
                placeholder="mcp / gmail"
                value={filters.source}
                onChange={(e) => change({ ...filters, source: e.target.value })}
              />
            </Field>
            <Field label="Actions" hint="Activity">
              <Input
                value={filters.action}
                onChange={(e) => change({ ...filters, action: e.target.value })}
              />
            </Field>
            <Field label="Status" hint="Activity">
              <Input
                value={filters.status}
                onChange={(e) => change({ ...filters, status: e.target.value })}
              />
            </Field>
            <Label className="flex items-center gap-2">
              <Checkbox
                checked={filters.changesOnly}
                onCheckedChange={(value) =>
                  change({ ...filters, changesOnly: value === true })
                }
              />
              {t("Changes only")}
            </Label>
          </ListFilterToolbar>
        </ListFilterDisclosure>
      }
    >
      {content}
    </ListLayout>
  );
}
