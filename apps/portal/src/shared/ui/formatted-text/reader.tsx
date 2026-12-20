import { useDeferredValue, useMemo, useState } from "react";
import { ChevronDown, ChevronUp, CodeXml, Text, Undo2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import { analyze, MAX_TEXT_LENGTH } from "./analysis";
import { CopyText, ReaderPages } from "./controls";
import { DocumentBody } from "./document";
import { JsonBlock } from "./json-view";
import { useTextEdits } from "./editing";
import { EditableText } from "./inline-edit";
import "./reader.css";

type ReaderProps = { text: string; className?: string };

// Bound layout work even if a provider returns megabytes without a space.
// Move a page boundary past a surrogate pair or CRLF rather than splitting it.
function boundary(text: string, index: number) {
  if (index <= 0 || index >= text.length) return index;
  const before = text.charCodeAt(index - 1);
  return (before >= 0xd800 && before <= 0xdbff) ||
    (before === 13 && text[index] === "\n")
    ? index + 1
    : index;
}

export function FormattedText({
  text,
  className,
  onSave,
  onDraftChange,
}: ReaderProps & {
  onSave?: (next: string) => Promise<void>;
  onDraftChange?: (next: string) => void;
}) {
  const { t } = usePortalI18n();
  const content = useMemo(() => analyze(text), [text]);
  const [original, setOriginal] = useState(false);
  const [expanded, setExpanded] = useState(false);
  const [currentPage, setCurrentPage] = useState(0);
  const formatted = content.kind === "document" || content.kind === "json";
  const long = text.length > 4000 || text.split("\n", 66).length > 65;
  const limited = long && !expanded;
  const showSource = original && formatted;
  const { edit, undo, generation, error } = useTextEdits(
    text,
    onSave ?? onDraftChange,
  );
  const canEdit =
    edit &&
    (content.kind === "document" ||
      (content.kind === "plain" && /\b\d{4}-\d\d-\d\d\b/.test(text)));

  const pages =
    showSource || content.kind === "raw"
      ? Math.ceil(text.length / MAX_TEXT_LENGTH)
      : 1;
  const page = Math.min(currentPage, Math.max(0, pages - 1));
  const visible =
    pages > 1
      ? text.slice(
          boundary(text, page * MAX_TEXT_LENGTH),
          boundary(text, (page + 1) * MAX_TEXT_LENGTH),
        )
      : text;

  return (
    <div className={cn("qf-reader", className)}>
      {(formatted || long || undo || (canEdit && onSave)) && (
        <div className="reader-tools">
          {formatted && (
            <Button
              type="button"
              size="sm"
              variant="ghost"
              onClick={() => setOriginal(!original)}
            >
              {original ? (
                <Text aria-hidden="true" />
              ) : (
                <CodeXml aria-hidden="true" />
              )}
              {t(original ? "Show formatted" : "Show original")}
            </Button>
          )}
          {(content.kind !== "json" || original) && (
            <CopyText value={text} label="Copy original" />
          )}
          <ReaderPages
            count={pages}
            pageSize={1}
            offset={page}
            setOffset={setCurrentPage}
          />
          {long && (
            <Button
              type="button"
              size="sm"
              variant="ghost"
              aria-expanded={expanded}
              onClick={() => setExpanded(!expanded)}
            >
              {expanded ? (
                <ChevronUp aria-hidden="true" />
              ) : (
                <ChevronDown aria-hidden="true" />
              )}
              {t(expanded ? "Show less" : "Show more")}
            </Button>
          )}
          {canEdit && onSave && !showSource && (
            <span
              role="status"
              className="reader-save-state"
              data-hint={(!edit.pending && !undo) || undefined}
            >
              {edit.pending
                ? t("Saving…")
                : undo
                  ? t("Saved")
                  : t("Changes save automatically.")}
            </span>
          )}
          {undo && (
            <Button
              type="button"
              size="sm"
              variant="ghost"
              disabled={edit?.pending}
              onClick={undo}
            >
              <Undo2 aria-hidden="true" />
              {t("Undo")}
            </Button>
          )}
        </div>
      )}
      {error && (
        <p role="alert" className="text-destructive">
          {error}
        </p>
      )}
      <div
        key={page}
        className={limited ? "reader-limited" : undefined}
        tabIndex={limited ? 0 : undefined}
        role={limited ? "region" : undefined}
        aria-label={limited ? t("Content") : undefined}
      >
        {showSource ? (
          <pre
            dir="auto"
            aria-label={t("Original text")}
            className="reader-original"
          >
            {visible}
          </pre>
        ) : content.kind === "json" ? (
          <JsonBlock raw={text} />
        ) : content.kind === "document" ? (
          <div className="reader-body">
            <DocumentBody
              key={generation}
              text={text}
              tokens={content.tokens}
              edit={edit}
            />
          </div>
        ) : (
          <p dir="auto" className="reader-plain">
            {content.kind === "plain" ? (
              <EditableText key={generation} text={text} edit={edit} />
            ) : (
              visible
            )}
          </p>
        )}
      </div>
    </div>
  );
}

// The editor retains the authoritative value. Do no parsing while closed.
export function TextPreview({
  text,
  className,
  label,
  onChange,
}: ReaderProps & { label?: string; onChange?: (next: string) => void }) {
  const { t } = usePortalI18n();
  const [open, setOpen] = useState(false);
  const deferred = useDeferredValue(text);
  // An edit must address the current textarea, never a deferred snapshot.
  const value = onChange ? text : deferred;
  return (
    <details
      className={cn("qf-preview", className)}
      open={open}
      onToggle={(e) => setOpen(e.currentTarget.open)}
    >
      <summary aria-label={label ? t("Preview") + " · " + t(label) : undefined}>
        {t("Preview")}
      </summary>
      {open && <FormattedText text={value} onDraftChange={onChange} />}
    </details>
  );
}
