import { useState, type ReactNode } from "react";
import { CalendarDays, Check, Pencil, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import type { ReaderEdit } from "./editing";
import { LinkedText } from "./linked-text";
import "./document-edits.css";

export function InlineEdit({
  edit,
  value,
  field,
  children,
}: {
  edit: ReaderEdit;
  value: string;
  field?: string;
  children?: ReactNode;
}) {
  const { t } = usePortalI18n();
  const [draft, setDraft] = useState<string>();
  const label =
    (field ? t("Edit field") : t("Edit date")) + " · " + (field || value);
  if (draft === undefined) {
    const control = (
      <Button
        type="button"
        variant="ghost"
        size="sm"
        disabled={edit.pending}
        aria-label={label}
        title={label}
        onClick={() => setDraft(value)}
      >
        {field ? (
          <Pencil />
        ) : (
          <>
            <time dateTime={value}>{value}</time>
            <CalendarDays />
          </>
        )}
      </Button>
    );
    return field ? (
      <div className="reader-field-value">
        <div>{children}</div>
        {control}
      </div>
    ) : (
      control
    );
  }

  const valid = field ? !!draft.trim() : draft.length === 10;
  function save() {
    if (!valid || edit.pending || draft === undefined) return;
    setDraft(undefined);
    if (draft !== value) edit.change(draft);
  }

  return (
    <span className="reader-inline-edit">
      <Input
        type={field ? "text" : "date"}
        aria-label={label}
        autoFocus
        disabled={edit.pending}
        value={draft}
        onChange={(event) => setDraft(event.target.value)}
        onKeyDown={(event) => {
          if (event.nativeEvent.isComposing) return;
          if (event.key === "Enter" || event.key === "Escape") {
            event.preventDefault();
            event.stopPropagation();
            if (event.key === "Enter") save();
            else setDraft(undefined);
          }
        }}
      />
      <Button
        type="button"
        size="sm"
        disabled={!valid || edit.pending}
        aria-label={t("Save")}
        title={t("Save")}
        onClick={save}
      >
        <Check />
      </Button>
      <Button
        type="button"
        variant="ghost"
        size="sm"
        aria-label={t("Cancel")}
        title={t("Cancel")}
        onClick={() => setDraft(undefined)}
      >
        <X />
      </Button>
    </span>
  );
}

export function EditableText({
  text,
  edit,
}: {
  text: string;
  edit?: ReaderEdit;
}) {
  return (
    <LinkedText
      key={text}
      text={text}
      renderDate={
        edit &&
        ((value, start) => (
          <InlineEdit
            key={value}
            value={value}
            edit={{
              pending: edit.pending,
              change: (date) =>
                edit.change(
                  text.slice(0, start) +
                    date +
                    text.slice(start + value.length),
                ),
            }}
          />
        ))
      }
    />
  );
}
