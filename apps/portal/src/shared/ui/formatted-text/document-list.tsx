import { useState, type ReactNode } from "react";
import type { Tokens } from "marked";
import { ChevronDown, ChevronUp, GripVertical } from "lucide-react";
import { Button } from "@/components/ui/button";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import type { ReaderEdit } from "./editing";

// Keep drag state within one sibling list. Never accept data dragged from
// another block, another document or an external application.
export function DocumentList({
  list,
  children,
  edit,
  move,
}: {
  list: Tokens.List;
  children: ReactNode[];
  edit?: ReaderEdit;
  move?: (from: number, to: number) => void;
}) {
  const { t, direction, language } = usePortalI18n();
  const [drag, setDrag] = useState<{ from: number; to: number }>();
  const boxes = list.items.filter((item) => item.task);
  const done = boxes.filter((item) => item.checked).length;
  const count = boxes.length;
  const items = list.items.map((item, i) => (
    <li
      key={i}
      dir="auto"
      className={item.task ? "reader-check" : undefined}
      data-reorder={move ? true : undefined}
      data-drop={drag?.to === i && i !== drag.from ? true : undefined}
      onDragOver={(event) => {
        if (!drag || edit?.pending) return;
        event.preventDefault();
        if (drag.to !== i) setDrag({ ...drag, to: i });
      }}
      onDrop={(event) => {
        if (!drag) return;
        event.preventDefault();
        event.stopPropagation();
        if (drag.from !== i && !edit?.pending) move?.(drag.from, i);
        setDrag(undefined);
      }}
    >
      {move && (
        <span className="reader-move" dir={direction}>
          <span
            aria-hidden="true"
            draggable={!edit?.pending}
            title={t("Drag to reorder")}
            onDragStart={(event) => {
              event.dataTransfer.effectAllowed = "move";
              event.dataTransfer.setData("text/plain", "");
              setDrag({ from: i, to: i });
            }}
            onDragEnd={() => setDrag(undefined)}
          >
            <GripVertical size={15} />
          </span>
          <Button
            type="button"
            variant="ghost"
            size="sm"
            aria-label={t("Move up")}
            title={t("Move up")}
            disabled={edit?.pending || i === 0}
            onClick={() => move(i, i - 1)}
          >
            <ChevronUp />
          </Button>
          <Button
            type="button"
            variant="ghost"
            size="sm"
            aria-label={t("Move down")}
            title={t("Move down")}
            disabled={edit?.pending || i === list.items.length - 1}
            onClick={() => move(i, i + 1)}
          >
            <ChevronDown />
          </Button>
        </span>
      )}
      {children[i]}
    </li>
  ));
  return (
    <>
      {count > 0 && (
        <div className="reader-progress">
          <progress
            aria-label={t("Checklist progress")}
            value={done}
            max={count}
          />
          <bdi>
            {done.toLocaleString(language)}/{count.toLocaleString(language)}
          </bdi>
          <bdi>
            {(done / count).toLocaleString(language, { style: "percent" })}
          </bdi>
        </div>
      )}
      {list.ordered ? (
        <ol start={Number(list.start)}>{items}</ol>
      ) : (
        <ul>{items}</ul>
      )}
    </>
  );
}
