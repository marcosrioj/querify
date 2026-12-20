import { useRef, useState } from "react";
import { useBeforeUnload, useBlocker } from "react-router-dom";
import { Plus, Save } from "lucide-react";
import { useForm, type UseFormReturn } from "react-hook-form";
import { toast } from "sonner";
import { useModuleWrite } from "@/domains/modules/query-keys";
import { Field } from "@/domains/modules/controls";
import { usePortalTimeZone } from "@/domains/settings/settings-hooks";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import {
  Button,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
  Form,
  Input,
  FormSectionHeading,
} from "@/shared/ui";
import { TextPreview } from "@/shared/ui/formatted-text";
import {
  TextField,
  TextareaField,
  SearchSelectField,
  SwitchField,
  SelectField,
} from "@/shared/ui/form-fields";
import { dayNow, newDraft, writeBody } from "./dates";
import { useTasks } from "./hooks";
import { EventFields } from "./event-fields";
import type { EditorDraft, Entry, Kind } from "./types";

export function CreateDialog({
  kind,
  seed = {},
  label,
  small = false,
}: {
  kind: Kind;
  seed?: Partial<EditorDraft>;
  label?: string;
  small?: boolean;
}) {
  const { t } = usePortalI18n();
  const [open, set] = useState(false);
  const dirty = useRef(false);
  const title = label ?? (kind === "tasks" ? "New task" : "New event");
  return (
    <Dialog
      open={open}
      onOpenChange={(next) => {
        if (next || !dirty.current || window.confirm(t("Discard changes?"))) {
          dirty.current = false;
          set(next);
        }
      }}
    >
      <DialogTrigger asChild>
        <Button
          size={small ? "sm" : "md"}
          variant={small ? "outline" : "primary"}
        >
          <Plus />
          {t(title)}
        </Button>
      </DialogTrigger>
      <DialogContent
        className="max-h-[90dvh] overflow-y-auto sm:max-w-2xl"
        aria-describedby={undefined}
      >
        <DialogHeader>
          <DialogTitle>{t(title)}</DialogTitle>
        </DialogHeader>
        <Editor
          kind={kind}
          seed={seed}
          close={() => {
            dirty.current = false;
            set(false);
          }}
          changed={() => {
            dirty.current = true;
          }}
        />
      </DialogContent>
    </Dialog>
  );
}

function Repeats({ form }: { form: UseFormReturn<EditorDraft> }) {
  const { t, language } = usePortalI18n();
  const { control, watch, register } = form;
  const frequency = watch("recurrence");
  return (
    <>
      <SelectField
        control={control}
        name="recurrence"
        label="Repeat"
        description="Series"
        options={[
          { value: "none", label: "None" },
          { value: "daily", label: "Day" },
          { value: "weekly", label: "Week" },
          { value: "monthly", label: "Month" },
          { value: "yearly", label: "Year" },
        ]}
      />
      {frequency !== "none" && (
        <>
          <Field label="Interval" hint="Repeat">
            <Input
              type="number"
              min={1}
              max={99}
              required
              {...register("recurrenceInterval", { valueAsNumber: true })}
            />
          </Field>
          <Field label="Occurrences" hint="Series">
            <Input
              type="number"
              disabled={Boolean(watch("recurrenceUntil"))}
              min={2}
              max={999}
              {...register("recurrenceCount", {
                setValueAs: (v) => (v ? Number(v) : undefined),
              })}
            />
          </Field>
          <TextField
            control={control}
            name="recurrenceUntil"
            disabled={Boolean(watch("recurrenceCount"))}
            label="Effective until"
            type="date"
            description="Series"
          />
          {frequency === "weekly" && (
            <fieldset className="sm:col-span-2">
              <legend className="text-sm">{t("Week")}</legend>
              <div className="flex flex-wrap gap-2">
                {["MO", "TU", "WE", "TH", "FR", "SA", "SU"].map((day, i) => (
                  <label
                    key={day}
                    className="flex items-center gap-1 p-2 text-sm"
                  >
                    <input
                      type="checkbox"
                      value={day}
                      {...register("recurrenceDays")}
                    />
                    {new Intl.DateTimeFormat(language, {
                      weekday: "short",
                      timeZone: "UTC",
                    }).format(Date.UTC(2024, 0, 1 + i))}
                  </label>
                ))}
              </div>
            </fieldset>
          )}
        </>
      )}
    </>
  );
}

export function Editor({
  kind,
  entry: initialEntry,
  seed,
  close,
  changed,
}: {
  kind: Kind;
  entry?: Entry;
  seed?: Partial<EditorDraft>;
  close: () => void;
  changed?: () => void;
}) {
  const { t } = usePortalI18n();
  const zone = usePortalTimeZone();
  // Hold the version the editor loaded even if a refetch discovers another edit.
  const [entry] = useState(initialEntry);
  const [detailed, setDetailed] = useState(false);
  const write = useModuleWrite("planning");
  const lists = useTasks({ pageSize: 1 }, kind === "tasks");
  const base = newDraft(kind === "tasks" ? "" : dayNow(zone), zone, entry);
  const form = useForm<EditorDraft>({ defaultValues: { ...base, ...seed } });
  const {
    control,
    watch,
    formState: { isDirty },
  } = form;
  const skip = useRef(false);
  const leave = () => {
    skip.current = true;
    close();
  };
  useBeforeUnload((event) => {
    if (isDirty && !skip.current) event.preventDefault();
  });
  useBlocker(
    () => isDirty && !skip.current && !window.confirm(t("Discard changes?")),
  );
  const task = kind === "tasks";
  const save = form.handleSubmit(async (draft) => {
    if (
      !draft.title.trim() ||
      (!entry && draft.recurrence !== "none" && task && !draft.dueDate)
    ) {
      toast.error(t("The submitted data is invalid."));
      setDetailed(true);
      return;
    }
    let body;
    try {
      body = writeBody(kind, draft, entry);
    } catch {
      toast.error(t("Invalid or ambiguous time."));
      return;
    }
    write.mutate(
      {
        method: entry ? "PUT" : "POST",
        path: "/" + kind + (entry ? "/" + entry.id : ""),
        body,
      },
      {
        onSuccess: () => {
          toast.success(t("Saved"));
          leave();
        },
      },
    );
  });
  return (
    <Form {...form}>
      <form
        onSubmit={save}
        onChange={changed}
        className="grid min-w-0 grid-cols-1 gap-4"
      >
        <fieldset
          disabled={write.isPending}
          className="grid min-w-0 grid-cols-1 gap-4"
        >
          <TextField
            control={control}
            name="title"
            label="Title"
            description={task ? "Task" : "Event"}
          />
          <TextareaField
            control={control}
            name="description"
            label="Details"
            description="Optional context"
          />
          <TextPreview
            text={watch("description")}
            onChange={(value) => {
              form.setValue("description", value, {
                shouldDirty: true,
                shouldValidate: true,
              });
              changed?.();
            }}
          />
          <div className="grid min-w-0 grid-cols-1 gap-4 sm:grid-cols-2 [&>div]:min-w-0 [&_input]:min-w-0">
            {task ? (
              <>
                <SearchSelectField
                  control={control}
                  name="listId"
                  label="List"
                  description="Tasks"
                  disabled={!!entry || !!seed?.parentId}
                  options={(lists.data?.lists ?? []).map((list) => ({
                    value: list.id,
                    label: list.id === "inbox" ? t("Inbox") : list.title,
                  }))}
                />
                <TextField
                  control={control}
                  name="dueDate"
                  type="date"
                  label="Scheduled date"
                  description="Planning"
                />
                {(detailed || watch("deadline")) && (
                  <TextField
                    control={control}
                    name="deadline"
                    label="Deadline"
                    type="date"
                    description="Effective until"
                  />
                )}
                {detailed && (
                  <SwitchField
                    control={control}
                    name="completed"
                    label="Completed"
                    description="Status"
                  />
                )}
              </>
            ) : (
              <EventFields form={form} detailed={detailed} />
            )}
          </div>
          <Button
            type="button"
            className="w-fit"
            variant="outline"
            aria-expanded={detailed}
            onClick={() => setDetailed(!detailed)}
          >
            {t(detailed ? "Simple" : "Detailed")}
          </Button>
          {!entry && (detailed || watch("recurrence") !== "none") && (
            <div className="grid min-w-0 grid-cols-1 gap-4 sm:grid-cols-2 [&>div]:min-w-0 [&_input]:min-w-0">
              <Repeats form={form} />
            </div>
          )}
          {entry?.seriesId && (
            <FormSectionHeading title="One occurrence" description="Series" />
          )}
        </fieldset>
        <div className="flex flex-wrap justify-end gap-2">
          <Button
            type="button"
            variant="outline"
            disabled={write.isPending}
            onClick={() => {
              if (!isDirty || window.confirm(t("Discard changes?"))) leave();
            }}
          >
            {t("Cancel")}
          </Button>
          <Button
            type="submit"
            disabled={write.isPending || !watch("title").trim()}
          >
            <Save />
            {t(write.isPending ? "Pending" : "Save")}
          </Button>
        </div>
      </form>
    </Form>
  );
}
