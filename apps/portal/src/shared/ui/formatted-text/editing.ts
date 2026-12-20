import { useRef, useState } from "react";
import { toErrorMessage } from "@/platform/api/api-error";

export type ReaderEdit = {
  change: (next: string) => void;
  pending: boolean;
};

type Revision = {
  source: string;
  past: string[];
  generation: number;
  expected?: string;
  saving?: boolean;
};

// Keep undo local to this field and this visit. A refetch with unrelated
// content invalidates both the undo chain and any open cell/field editors.
export function useTextEdits(
  text: string,
  commit?: (next: string) => void | Promise<void>,
) {
  const [revision, setRevision] = useState<Revision>({
    source: text,
    past: [],
    generation: 0,
  });
  const busy = useRef(false);
  const [error, setError] = useState<string>();
  if (text !== revision.source) {
    if (text === revision.expected) {
      setRevision({ ...revision, source: text, expected: undefined });
    } else {
      setRevision({
        source: text,
        past: [],
        generation: revision.generation + 1,
        saving: revision.saving,
      });
    }
  }

  const { past, generation, expected, saving } = revision;
  async function apply(next: string, undo = false) {
    if (!commit || busy.current || text === next) return;
    busy.current = true;
    setError(undefined);
    setRevision({
      source: text,
      past,
      generation,
      expected: next,
      saving: true,
    });
    try {
      await commit(next);
      setRevision((current) =>
        current.generation === generation
          ? {
              ...current,
              saving: false,
              past: undo ? past.slice(0, -1) : [...past.slice(-19), text],
            }
          : { ...current, saving: false },
      );
    } catch (reason) {
      setError(toErrorMessage(reason));
      setRevision((current) => ({
        ...current,
        expected: undefined,
        saving: false,
      }));
    } finally {
      busy.current = false;
    }
  }
  return {
    generation,
    error,
    edit: commit
      ? { change: (next: string) => void apply(next), pending: !!saving }
      : undefined,
    undo:
      commit && past.length && expected === undefined
        ? () => void apply(past[past.length - 1], true)
        : undefined,
  };
}
