import { useState } from "react";
import { CalendarDays } from "lucide-react";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import type { TableChange } from "./table-actions";

export function TableEditor({
  cell,
  values,
  markdown,
  pending,
  close,
  save,
}: {
  cell: { row: number; column: number } | "new";
  values: string[][];
  markdown: boolean;
  pending: boolean;
  close: () => void;
  save: (action: TableChange) => boolean;
}) {
  const { t, direction } = usePortalI18n();
  const [invalid, setInvalid] = useState(false);
  const [dateField, setDateField] = useState<number>();
  const [draft, setDraft] = useState(() =>
    cell === "new" ? values[0].map(() => "") : [values[cell.row][cell.column]],
  );
  const apply = () => {
    if (pending) return;
    const ok = save(
      cell === "new"
        ? { kind: "add", values: draft }
        : { kind: "edit", ...cell, value: draft[0] },
    );
    if (ok) close();
    else setInvalid(true);
  };
  // A preview may already be part of an edit form. Never submit that form.
  return (
    <Dialog open onOpenChange={(open) => !open && close()}>
      <DialogContent
        dir={direction}
        aria-describedby={undefined}
        onKeyDown={(event) => {
          if (
            event.key === "Enter" &&
            !event.nativeEvent.isComposing &&
            !(event.shiftKey && !markdown) &&
            !(event.target instanceof HTMLButtonElement)
          ) {
            event.preventDefault();
            apply();
          }
        }}
      >
        <DialogHeader>
          <DialogTitle>
            {t(cell === "new" ? "Add row" : "Edit cell")}
          </DialogTitle>
        </DialogHeader>
        <div className="space-y-3">
          {draft.map((value, i) => {
            const column = cell === "new" ? i : cell.column;
            const date = dateField === i;
            const isoDate = /^\d{4}-\d{2}-\d{2}$/;
            const canPickDate =
              isoDate.test(value) ||
              (!value &&
                values.slice(1).some((row) => isoDate.test(row[column])));
            const Field = markdown || date ? Input : Textarea;
            return (
              <div
                key={column}
                className="flex items-end gap-2 text-sm [overflow-wrap:anywhere]"
              >
                <label className="grid min-w-0 flex-1 gap-1">
                  <bdi>
                    {values[0][column] ||
                      t("Column {number}", { number: column + 1 })}
                  </bdi>
                  <Field
                    aria-label={cell === "new" ? undefined : t("Edit cell")}
                    type={date ? "date" : undefined}
                    dir="auto"
                    value={value}
                    disabled={pending}
                    onChange={(event) => {
                      setInvalid(false);
                      setDraft(
                        draft.map((v, j) => (i === j ? event.target.value : v)),
                      );
                    }}
                  />
                </label>
                {(date || canPickDate) && (
                  <Button
                    type="button"
                    variant="ghost"
                    aria-pressed={date}
                    aria-label={t("Edit date")}
                    title={t("Edit date")}
                    disabled={pending}
                    onClick={() => setDateField(date ? undefined : i)}
                  >
                    <CalendarDays aria-hidden="true" />
                  </Button>
                )}
              </div>
            );
          })}
        </div>
        {invalid && (
          <p role="alert" className="mt-3 text-sm text-destructive">
            {t("The submitted data is invalid.")}
          </p>
        )}
        <DialogFooter>
          <Button type="button" variant="ghost" onClick={close}>
            {t("Cancel")}
          </Button>
          <Button type="button" onClick={apply} disabled={pending}>
            {t("Save")}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
