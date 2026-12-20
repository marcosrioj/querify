import { useState } from "react";
import { Loader2, Sparkles } from "lucide-react";
import {
  Button,
  ContextHint,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  Label,
  Textarea,
} from "@/shared/ui";
import { translateText } from "@/shared/lib/i18n-core";
import type { SourceGenerateSpaceRequestDto } from "@/domains/sources/types";

type SourceGenerateSpaceDialogProps = {
  open: boolean;
  sourceLabel: string;
  isPending: boolean;
  onOpenChange: (open: boolean) => void;
  onSubmit: (request: SourceGenerateSpaceRequestDto) => Promise<void>;
};

export function SourceGenerateSpaceDialog({
  open,
  sourceLabel,
  isPending,
  onOpenChange,
  onSubmit,
}: SourceGenerateSpaceDialogProps) {
  const [extractionGoal, setExtractionGoal] = useState("");
  const [contentHint, setContentHint] = useState("");

  async function handleSubmit() {
    if (isPending) {
      return;
    }

    await onSubmit({
      extractionGoal: extractionGoal.trim() || null,
      contentHint: contentHint.trim() || null,
    });
    onOpenChange(false);
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle>{translateText("Generate Q&A space")}</DialogTitle>
          <DialogDescription>
            {translateText(
              "Create an internal draft from {source}. Review it before publishing.",
              { source: sourceLabel },
            )}
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-5">
          <section className="rounded-md border border-border bg-muted/20 p-4">
            <div className="flex items-start gap-3">
              <div className="inline-flex size-9 shrink-0 items-center justify-center rounded-md bg-primary/10 text-primary">
                <Sparkles className="size-4" aria-hidden="true" />
              </div>
              <div className="min-w-0 space-y-2">
                <h3 className="text-sm font-medium">
                  {translateText("Automatic generation plan")}
                </h3>
                <p className="text-sm text-muted-foreground">
                  {translateText(
                    "Drafts use source metadata and its location. Querify does not read the file or web page.",
                  )}
                </p>
                <ul className="grid gap-1.5 text-sm text-muted-foreground sm:grid-cols-2">
                  <li>
                    {translateText(
                      "The name, slug and language are set automatically.",
                    )}
                  </li>
                  <li>
                    {translateText(
                      "Drafts stay internal until you publish them.",
                    )}
                  </li>
                  <li>
                    {translateText(
                      "Querify sets the number of questions and answers.",
                    )}
                  </li>
                  <li>
                    {translateText("Answers cite the source as evidence.")}
                  </li>
                </ul>
              </div>
            </div>
          </section>

          <section className="space-y-3">
            <h3 className="text-sm font-medium">
              {translateText("Manual guidance")}
            </h3>
            <div className="grid gap-4">
              <LabeledTextarea
                label="Draft goal"
                hint="This goal is included in the draft."
                value={extractionGoal}
                onChange={setExtractionGoal}
                placeholder="Audience or support topic"
              />
              <LabeledTextarea
                label="Review note"
                hint="Add a note to help reviewers check the source."
                value={contentHint}
                onChange={setContentHint}
                placeholder="Section or topic to check"
              />
            </div>
          </section>

          <div className="rounded-md border border-border bg-muted/20 p-3 text-sm text-muted-foreground">
            {translateText("Check the run status on this source page.")}
          </div>
        </div>

        <DialogFooter>
          <Button
            type="button"
            variant="outline"
            disabled={isPending}
            onClick={() => onOpenChange(false)}
          >
            {translateText("Cancel")}
          </Button>
          <Button type="button" disabled={isPending} onClick={handleSubmit}>
            {isPending ? (
              <Loader2 className="size-4 animate-spin" />
            ) : (
              <Sparkles className="size-4" />
            )}
            {translateText("Start generation")}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

function LabeledTextarea({
  label,
  hint,
  value,
  placeholder,
  onChange,
}: {
  label: string;
  hint: string;
  value: string;
  placeholder?: string;
  onChange: (value: string) => void;
}) {
  return (
    <div className="space-y-2">
      <div className="flex items-center gap-1.5">
        <Label>{translateText(label)}</Label>
        <ContextHint content={translateText(hint)} />
      </div>
      <Textarea
        value={value}
        placeholder={placeholder ? translateText(placeholder) : undefined}
        onChange={(event) => onChange(event.target.value)}
      />
    </div>
  );
}
