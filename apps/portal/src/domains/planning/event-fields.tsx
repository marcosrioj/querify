import { useFieldArray, type UseFormReturn } from "react-hook-form";
import {
  TextField,
  SearchSelectField,
  SelectField,
  SwitchField,
} from "@/shared/ui/form-fields";
import { Field } from "@/domains/modules/controls";
import { Button, Input } from "@/shared/ui";
import { getTimeZoneOptions } from "@/shared/lib/time-zone";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import type { EditorDraft } from "./types";

const zones = getTimeZoneOptions();
const colours = [
  "#7986cb",
  "#33b679",
  "#8e24aa",
  "#e67c73",
  "#f6bf26",
  "#f4511e",
  "#039be5",
  "#616161",
  "#3f51b5",
  "#0b8043",
  "#d50000",
];
export function EventColour({ id }: { id: string }) {
  return (
    <span
      className="size-3 shrink-0 rounded-full ring-1 ring-border"
      style={{ backgroundColor: colours[Number(id) - 1] }}
      aria-hidden
    />
  );
}

export function EventFields({
  form,
  detailed,
}: {
  form: UseFormReturn<EditorDraft>;
  detailed: boolean;
}) {
  const { t } = usePortalI18n();
  const { control, watch, register, setValue } = form;
  const reminders = useFieldArray({ control, name: "reminders" });
  return (
    <>
      <div className="sm:col-span-2">
        <SwitchField
          control={control}
          name="allDay"
          label="All day"
          description="Date"
        />
      </div>
      {watch("allDay") ? (
        <>
          <TextField
            control={control}
            name="dueDate"
            label="Start"
            type="date"
            description="Date"
          />
          <TextField
            control={control}
            name="endDate"
            label="End"
            type="date"
            description="Effective until"
          />
        </>
      ) : (
        <>
          <TextField
            control={control}
            name="start"
            label="Start"
            type="datetime-local"
            description={watch("zone")}
          />
          <TextField
            control={control}
            name="end"
            label="End"
            type="datetime-local"
            description={watch("zone")}
          />
        </>
      )}
      {detailed && (
        <>
          <SearchSelectField
            control={control}
            name="zone"
            label="Time zone"
            description="Event"
            options={zones}
          />
          <TextField
            control={control}
            name="location"
            label="Location"
            description="Optional context"
          />
          <SelectField
            control={control}
            name="visibility"
            label="Visibility"
            description="Access"
            options={[
              { value: "default", label: "Default" },
              { value: "private", label: "Private" },
              { value: "public", label: "Public" },
            ]}
          />
          <SelectField
            control={control}
            name="transparency"
            label="Availability"
            description="Conflict"
            options={[
              { value: "opaque", label: "Busy" },
              { value: "transparent", label: "Available" },
            ]}
          />
          <div className="sm:col-span-2">
            <div
              role="group"
              aria-label={t("Color")}
              className="flex flex-wrap items-center gap-1"
            >
              {["", ...colours].map((color, i) => {
                const key = i ? String(i) : "";
                return (
                  <Button
                    key={color}
                    type="button"
                    variant={watch("colorId") === key ? "secondary" : "ghost"}
                    aria-label={t("Color") + " " + (i || t("Default"))}
                    aria-pressed={watch("colorId") === key}
                    onClick={() =>
                      setValue("colorId", key, { shouldDirty: true })
                    }
                  >
                    {i ? <EventColour id={key} /> : t("Default")}
                  </Button>
                );
              })}
            </div>
          </div>
          <SelectField
            control={control}
            name="reminderMode"
            label="Reminders"
            description="Minutes before"
            options={[
              { value: "default", label: "Default" },
              { value: "none", label: "None" },
              { value: "custom", label: "Custom" },
            ]}
          />
          {watch("reminderMode") === "custom" && (
            <>
              <Button
                type="button"
                variant="outline"
                className="self-end"
                disabled={reminders.fields.length >= 5}
                onClick={() =>
                  reminders.append({ method: "popup", minutes: 10 })
                }
              >
                + {t("Reminders")}
              </Button>
              {reminders.fields.map((item, i) => (
                <div
                  key={item.id}
                  className="grid gap-2 sm:col-span-2 sm:grid-cols-[1fr_1fr_auto] sm:items-end"
                >
                  <SelectField
                    control={control}
                    name={`reminders.${i}.method`}
                    label="Method"
                    description="Reminders"
                    options={[
                      { value: "popup", label: "Notifications" },
                      { value: "email", label: "Email" },
                    ]}
                  />
                  <Field label="Minutes before" hint="Start">
                    <Input
                      type="number"
                      required
                      min={0}
                      max={40320}
                      {...register(`reminders.${i}.minutes`, {
                        valueAsNumber: true,
                      })}
                    />
                  </Field>
                  <Button
                    type="button"
                    variant="outline"
                    onClick={() => reminders.remove(i)}
                  >
                    {t("Remove")}
                  </Button>
                </div>
              ))}
            </>
          )}
        </>
      )}
    </>
  );
}
