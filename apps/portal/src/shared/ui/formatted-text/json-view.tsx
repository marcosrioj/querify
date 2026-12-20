import { useMemo, useState } from "react";
import { ChevronRight, ListTree, Table2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { CopyText, ReaderPages, ReaderTable } from "./controls";
import {
  formatJson,
  jsonTable,
  parseJson,
  type JsonGroup,
  type JsonScalar,
} from "./json";

// Large subtrees show one open child at a time. A fully expanded path
// mounts at most 25 + 31 × 5 siblings, plus one subtree of up to 128 values.
const MAX_OPEN_VALUES = 128;

function Token({ value }: { value: JsonScalar }) {
  return (
    <bdi dir="ltr" data-json={value.kind}>
      {value.raw}
    </bdi>
  );
}

function Property({ name }: { name?: string }) {
  return name ? (
    <>
      <bdi dir="ltr" data-json="key">
        {name}
      </bdi>
      :{" "}
    </>
  ) : null;
}

type GroupProps = {
  group: JsonGroup;
  depth?: number;
  name?: string;
  index?: number;
  comma?: string;
  raw?: string;
  branch?: { open: boolean; toggle: () => void };
};

function Group({
  group,
  depth = 0,
  name,
  index,
  comma = "",
  raw,
  branch,
}: GroupProps) {
  const { t, direction } = usePortalI18n();
  const root = raw !== undefined;
  const count = group.children.length;
  const large = group.valueCount > MAX_OPEN_VALUES;
  const pageSize = large && !root ? 5 : 25;
  const [expanded, setExpanded] = useState(root || (depth === 1 && count <= 8));
  const [activeChild, setActiveChild] = useState<number | null>(null);
  const open = branch?.open ?? expanded;
  const [tabular, setTabular] = useState(false);
  const [offset, setOffset] = useState(0);
  const table = useMemo(() => jsonTable(group), [group]);
  const formatted = useMemo(
    () => (root ? formatJson(group) : ""),
    [root, group],
  );
  const [start, end] = group.kind === "object" ? "{}" : "[]";
  const countLabel =
    group.kind === "object"
      ? t("Properties")
      : table
        ? t("Records")
        : t("Items");

  if (!count && !root)
    return (
      <div>
        <Property name={name} />
        {start}
        {end}
        {comma}
      </div>
    );
  return (
    <div className={root ? "qf-json" : undefined}>
      <div className={root ? "qf-json-header" : "qf-json-row"}>
        <button
          type="button"
          className="qf-json-toggle"
          aria-expanded={open}
          onClick={branch?.toggle ?? (() => setExpanded(!open))}
        >
          <ChevronRight
            aria-hidden="true"
            className={open ? "rotate-90" : undefined}
          />
          {root ? (
            "JSON"
          ) : (
            <span>
              {!name && (
                <span className="text-muted-foreground">[{index}] </span>
              )}
              <Property name={name} />
              {start}
              {(!open || tabular) && (
                <>
                  …{end}
                  {comma}
                </>
              )}
            </span>
          )}
          <span dir={direction} className="qf-json-count">
            {countLabel} {count}
          </span>
        </button>
        {open && table && (
          <div className="flex items-center gap-0.5" dir={direction}>
            <Button
              type="button"
              size="sm"
              variant={tabular ? "ghost" : "secondary"}
              aria-pressed={!tabular}
              onClick={() => setTabular(false)}
            >
              <ListTree aria-hidden="true" />
              {t("Tree")}
            </Button>
            <Button
              type="button"
              size="sm"
              variant={tabular ? "secondary" : "ghost"}
              aria-pressed={tabular}
              onClick={() => setTabular(true)}
            >
              <Table2 aria-hidden="true" />
              {t("Table")}
            </Button>
          </div>
        )}
        {root && (
          <div className="ms-auto flex flex-wrap items-center gap-1">
            <CopyText value={raw} label="Copy original" />
            <CopyText value={formatted} label="Copy formatted" />
          </div>
        )}
      </div>
      {open && (
        <div dir="ltr" className={root ? "qf-json-body" : undefined}>
          {tabular && table ? (
            <ReaderTable
              values={[
                table.headers.map((key) => JSON.parse(key) as string),
                ...table.rows.map((row) => row.map((value) => value.raw)),
              ]}
              page={{ size: pageSize, offset, setOffset }}
              renderCell={(row, column) =>
                row === 0 ? (
                  <bdi dir="ltr" data-json="key">
                    {table.headers[column]}
                  </bdi>
                ) : (
                  <Token value={table.rows[row - 1][column]} />
                )
              }
            />
          ) : (
            <>
              {root && start}
              <div className={depth < 6 ? "qf-json-children" : undefined}>
                {group.children
                  .slice(offset, offset + pageSize)
                  .map(({ key, value }, index) => {
                    const position = offset + index;
                    const separator = position + 1 < count ? "," : "";
                    return "raw" in value ? (
                      <div key={position}>
                        <Property name={key} />
                        <Token value={value} />
                        {separator}
                      </div>
                    ) : (
                      <Group
                        key={position}
                        group={value}
                        name={key}
                        index={position}
                        comma={separator}
                        depth={depth + 1}
                        branch={
                          large
                            ? {
                                open: activeChild === position,
                                toggle: () =>
                                  setActiveChild(
                                    activeChild === position ? null : position,
                                  ),
                              }
                            : undefined
                        }
                      />
                    );
                  })}
              </div>
              {end}
              {comma}
            </>
          )}
          {!(tabular && table) && (
            <ReaderPages
              count={count}
              pageSize={pageSize}
              offset={offset}
              setOffset={setOffset}
            />
          )}
        </div>
      )}
    </div>
  );
}

export function JsonBlock({ raw }: { raw: string }) {
  const group = useMemo(() => parseJson(raw), [raw]);
  if (!group)
    return (
      <pre className="whitespace-pre-wrap [overflow-wrap:anywhere]">{raw}</pre>
    );
  return <Group key={raw} group={group} raw={raw} />;
}
