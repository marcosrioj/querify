import { cloneElement, useId, type ReactElement } from "react";
import { usePortalI18n } from "@/shared/lib/use-portal-i18n";
import {
  ContextHint,
  Label,
  Select,
  SelectTrigger,
  SelectValue,
  SelectContent,
  SelectItem,
  TableCardSkeleton,
} from "@/shared/ui";
import { ErrorState } from "@/shared/ui/placeholder-state";

export function Field({
  label,
  hint,
  children,
}: {
  label: string;
  hint: string;
  children: ReactElement<{ id?: string }>;
}) {
  const id = useId();
  const { t } = usePortalI18n();
  return (
    <div className="grid min-w-0 gap-1.5">
      <div className="flex items-center gap-1">
        <Label htmlFor={id}>{t(label)}</Label>
        <ContextHint content={hint} />
      </div>
      {cloneElement(children, { id })}
    </div>
  );
}

export function Choice({
  id,
  label,
  value,
  onChange,
  options,
  disabled,
}: {
  id?: string;
  label: string;
  value: string;
  onChange: (v: string) => void;
  options: Record<string, string>;
  disabled?: boolean;
}) {
  const { t } = usePortalI18n();
  return (
    <Select value={value} onValueChange={onChange} disabled={disabled}>
      <SelectTrigger id={id} aria-label={t(label)} className="min-w-0 w-full">
        <SelectValue />
      </SelectTrigger>
      <SelectContent>
        {Object.entries(options).map(([key, name]) => (
          <SelectItem key={key} value={key}>
            {t(name)}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  );
}

export function QueryState({
  query,
}: {
  query: { error: unknown; refetch: () => unknown };
}) {
  return query.error ? (
    <ErrorState
      title="Request failed."
      error={query.error}
      retry={query.refetch}
    />
  ) : (
    <TableCardSkeleton />
  );
}
