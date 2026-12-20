import { Fragment, type ReactNode } from "react";
import { recognizedText } from "./links";

export function TextLink({
  target,
  children,
}: {
  target: string;
  children: ReactNode;
}) {
  return (
    <a
      href={target}
      title={target}
      target={/^https?:/.test(target) ? "_blank" : undefined}
      rel="noopener noreferrer"
    >
      {children}
    </a>
  );
}

export function LinkedText({
  text,
  renderDate,
}: {
  text: string;
  renderDate?: (value: string, start: number) => ReactNode;
}) {
  const parts: ReactNode[] = [];
  let at = 0;
  for (const part of recognizedText(text)) {
    const { start, value } = part;
    if (start > at) parts.push(text.slice(at, start));
    if (part.kind === "link")
      parts.push(
        <TextLink key={start} target={part.target}>
          {value}
        </TextLink>,
      );
    else if (part.kind === "time" && value.length === 10 && renderDate)
      parts.push(<Fragment key={start}>{renderDate(value, start)}</Fragment>);
    else if (part.kind === "time")
      parts.push(
        <time key={start} dateTime={value}>
          {value}
        </time>,
      );
    else
      parts.push(
        <bdi key={start} dir="ltr" className={"reader-" + part.kind}>
          {value}
        </bdi>,
      );
    at = start + value.length;
    if (parts.length >= 300) break;
  }
  parts.push(text.slice(at));
  return <>{parts}</>;
}
