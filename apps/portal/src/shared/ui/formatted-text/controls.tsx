import { useMemo, useState, type ReactNode } from "react";
import {
  ArrowDown,
  ArrowUp,
  ArrowUpDown,
  ChevronLeft,
  ChevronRight,
  Copy,
  Pencil,
  Plus,
  Save,
  Trash2,
  X,
} from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { ConfirmAction } from "@/shared/ui/confirm-action";
import type { ReaderEdit } from "./editing";
import {
  editableTable,
  visibleRows,
  type TableSort,
  type TableLocation,
  type TableChange,
} from "./table-actions";
import { TableEditor } from "./table-editor";
import "./table-controls.css";

function selectManualCopy(element: HTMLTextAreaElement | null) {
  if (element) {
    element.focus();
    element.select();
  }
}

export function CopyText({ value, label }: { value: string; label: string }) {
  const { t } = usePortalI18n();
  const [manual, setManual] = useState(false);
  async function copy() {
    try {
      await navigator.clipboard.writeText(value);
      setManual(false);
      toast.success(t("Copied"));
    } catch {
      setManual(true);
    }
  }
  return (
    <>
      <Button type="button" size="sm" variant="ghost" onClick={copy}>
        <Copy aria-hidden="true" />
        {t(label)}
      </Button>
      {manual && (
        <label className="w-full min-w-0 text-xs">
          {t("Copy the selected text manually.")}
          <textarea
            readOnly
            dir="auto"
            className="block w-full bg-background p-1 font-mono"
            value={value}
            ref={selectManualCopy}
          />
        </label>
      )}
    </>
  );
}

type TableProps = {
  rows?: ReactNode[][];
  renderCell?: (row: number, column: number, toggle?: () => void) => ReactNode;
  values: string[][];
  align?: ("left" | "center" | "right" | null)[];
  source?: TableLocation & { edit: ReaderEdit };
  page?: { size: number; offset: number; setOffset: (next: number) => void };
};

export function ReaderTable(props: TableProps) {
  // A tick preserves row positions, so keep the active sort and filter.
  // Remount on structural edits to discard stale dialog row indexes.
  const token = props.source?.token;
  const key =
    token?.type === "table"
      ? token.raw.replace(/\[[xX]\]/g, "[ ]").replaceAll("☑", "☐")
      : (token?.raw ?? JSON.stringify(props.values[0]));
  return <TableGrid key={key} {...props} />;
}

function RowPreview({ values }: { values: string[] }) {
  return (
    <span
      className="block max-h-32 overflow-auto [overflow-wrap:anywhere]"
      dir="auto"
    >
      {values.join(" · ")}
    </span>
  );
}

function TableGrid({
  rows,
  values,
  renderCell,
  align,
  source,
  page,
}: TableProps) {
  const { t, language, direction } = usePortalI18n();
  const [query, setQuery] = useState("");
  const [sort, setSort] = useState<TableSort>();
  const [editor, setEditor] = useState<
    { row: number; column: number } | "new"
  >();
  const table = useMemo(
    () => source && editableTable(source, values),
    [source, values],
  );
  const pending = !!source?.edit.pending;
  const [header] = values;
  const order = visibleRows(values, query, sort, language);
  const visible = page
    ? order.slice(page.offset, page.offset + page.size)
    : order;
  const canSaveOrder =
    table && sort && !query.trim() && order.some((row, i) => row !== i + 1);
  const save = (action: TableChange) => {
    if (!source || !table || pending) return false;
    const next = table.change(action);
    if (next === undefined) {
      if (action.kind !== "edit" && action.kind !== "add")
        toast.error(t("The submitted data is invalid."));
      return false;
    }
    source.edit.change(next);
    return true;
  };

  function cell(row: number, column: number) {
    const toggle =
      row && table?.markdown && !pending
        ? () => save({ kind: "toggle", row, column })
        : undefined;
    const node = renderCell
      ? renderCell(row, column, toggle)
      : rows?.[row][column];
    if (!table && row !== 0) return node;
    const active = sort?.column === column ? sort.direction : undefined;
    const Icon =
      active === "ascending"
        ? ArrowUp
        : active === "descending"
          ? ArrowDown
          : ArrowUpDown;
    return (
      <div className="reader-cell">
        <div className={row === 0 ? "reader-heading" : undefined}>
          {node}
          {row === 0 && (
            <button
              type="button"
              className="reader-sort"
              aria-label={
                header[column] || t("Column {number}", { number: column + 1 })
              }
              title={t("Sort")}
              onClick={() => {
                setSort(
                  active === "descending"
                    ? undefined
                    : {
                        column,
                        direction:
                          active === "ascending" ? "descending" : "ascending",
                      },
                );
                page?.setOffset(0);
              }}
            >
              <Icon aria-hidden="true" />
            </button>
          )}
        </div>
        {table && (
          <button
            type="button"
            className="reader-cell-action"
            title={t("Edit cell")}
            aria-label={t("Edit cell")}
            disabled={pending}
            onClick={() => setEditor({ row, column })}
          >
            <Pencil aria-hidden="true" />
          </button>
        )}
        {table?.canRemove && column === header.length - 1 && row !== 0 && (
          <ConfirmAction
            trigger={
              <button
                type="button"
                className="reader-cell-action"
                title={t("Delete row")}
                aria-label={t("Delete row")}
                disabled={pending}
              >
                <Trash2 aria-hidden="true" />
              </button>
            }
            title="Delete this row?"
            description={<RowPreview values={values[row]} />}
            confirmLabel="Delete"
            isPending={pending}
            onConfirm={() => save({ kind: "remove", row })}
          />
        )}
      </div>
    );
  }

  return (
    <>
      <div className="reader-table-controls" dir={direction}>
        <Input
          type="search"
          variant="sm"
          placeholder={t("Filter rows")}
          aria-label={t("Filter rows")}
          value={query}
          onChange={(event) => {
            setQuery(event.target.value);
            page?.setOffset(0);
          }}
          onKeyDown={(event) => {
            if (event.key === "Enter") event.preventDefault();
          }}
        />
        {query && (
          <>
            <span dir="ltr" aria-live="polite">
              {order.length} / {values.length - 1}
            </span>
            <Button
              type="button"
              size="sm"
              variant="ghost"
              aria-label={t("Clear filters")}
              onClick={() => {
                setQuery("");
                page?.setOffset(0);
              }}
            >
              <X aria-hidden="true" />
            </Button>
          </>
        )}
        {canSaveOrder && (
          <Button
            type="button"
            size="sm"
            variant="secondary"
            disabled={pending}
            onClick={() => save({ kind: "reorder", order })}
          >
            <Save aria-hidden="true" />
            {t("Save order")}
          </Button>
        )}
        {table?.canAdd && (
          <Button
            type="button"
            size="sm"
            variant="ghost"
            disabled={pending}
            onClick={() => setEditor("new")}
          >
            <Plus aria-hidden="true" />
            {t("Add row")}
          </Button>
        )}
      </div>
      <div
        className="reader-table"
        tabIndex={0}
        role="region"
        aria-label={t("Table details")}
      >
        <table>
          <thead>
            <tr>
              {header.map((_, index) => (
                <th
                  key={index}
                  scope="col"
                  data-align={align?.[index]}
                  aria-sort={
                    sort?.column === index ? sort.direction : undefined
                  }
                >
                  {cell(0, index)}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {visible.map((row) => (
              <tr key={row}>
                {header.map((_, column) => (
                  <td
                    key={column}
                    data-align={align?.[column]}
                    onDoubleClick={
                      table && !pending
                        ? (event) => {
                            if (
                              !(event.target as Element).closest(
                                "a, button, input, textarea",
                              )
                            )
                              setEditor({ row, column });
                          }
                        : undefined
                    }
                  >
                    {cell(row, column)}
                  </td>
                ))}
              </tr>
            ))}
            {!visible.length && (
              <tr>
                <td colSpan={header.length}>{t("No results found.")}</td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
      {table && editor && (
        <TableEditor
          cell={editor}
          values={values}
          markdown={table.markdown}
          pending={pending}
          save={save}
          close={() => setEditor(undefined)}
        />
      )}
      {page && (
        <ReaderPages
          count={order.length}
          pageSize={page.size}
          offset={page.offset}
          setOffset={page.setOffset}
        />
      )}
    </>
  );
}

export function ReaderPages({
  count,
  pageSize,
  offset,
  setOffset,
}: {
  count: number;
  pageSize: number;
  offset: number;
  setOffset: (offset: number) => void;
}) {
  const { t } = usePortalI18n();
  if (count <= pageSize) return null;
  return (
    <div
      dir="ltr"
      className="flex-wrap flex items-center gap-1 font-sans text-xs text-muted-foreground"
    >
      <Button
        type="button"
        size="sm"
        variant="ghost"
        aria-label={t("Previous page")}
        disabled={!offset}
        onClick={() => setOffset(offset - pageSize)}
      >
        <ChevronLeft aria-hidden="true" />
      </Button>
      <span aria-live="polite">
        {pageSize === 1
          ? offset + 1
          : `${offset + 1}–${Math.min(offset + pageSize, count)}`}{" "}
        / {count}
      </span>
      <Button
        type="button"
        size="sm"
        variant="ghost"
        aria-label={t("Next page")}
        disabled={offset + pageSize >= count}
        onClick={() => setOffset(offset + pageSize)}
      >
        <ChevronRight aria-hidden="true" />
      </Button>
    </div>
  );
}
