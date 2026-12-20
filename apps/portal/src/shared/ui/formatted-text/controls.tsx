import { useState, type ReactNode } from "react";
import { ChevronLeft, ChevronRight, Copy } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";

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

export function ReaderTable({
  rows: [header, ...rows],
  align,
}: {
  rows: ReactNode[][];
  align?: ("left" | "center" | "right" | null)[];
}) {
  const { t } = usePortalI18n();
  return (
    <div
      className="reader-table"
      tabIndex={0}
      role="region"
      aria-label={t("Table details")}
    >
      <table>
        <thead>
          <tr>
            {header.map((cell, index) => (
              <th key={index} scope="col" data-align={align?.[index]}>
                {cell}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((row, index) => (
            <tr key={index}>
              {row.map((cell, column) => (
                <td key={column} data-align={align?.[column]}>
                  {cell}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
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
