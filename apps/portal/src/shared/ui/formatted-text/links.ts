// Validate the entire destination, including destinations from reference links.
// The only relative targets are existing read routes on the current portal.
const id = /[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}/i;
const record = new RegExp(
  "/app/(?:planning/(?:tasks|events)|questions|answers)/" + id.source,
);
const internal = new RegExp("^" + record.source + "$");
const email =
  /[a-z0-9._%+-]{1,64}@(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.){1,8}[a-z]{2,63}/i;
const mail = new RegExp("^(?:mailto:)?(" + email.source + ")$", "i");
const phone = /\+[1-9]\d{0,3}(?:[ -]?\d){7,14}/;
const number = new RegExp("^(?:tel:)?(" + phone.source + ")$", "i");

export function linkTarget(text: string): string | null {
  if (text.length > 2048 || /[\p{Cc}\p{Cf}\\<>"']/u.test(text)) return null;
  if (internal.test(text)) return text;
  const mailbox = mail.exec(text)?.[1];
  if (
    mailbox &&
    !mailbox.startsWith(".") &&
    !/%[0-9a-f]{2}/i.test(mailbox) &&
    !mailbox.includes("..") &&
    !mailbox.includes(".@")
  ) {
    return "mailto:" + mailbox;
  }
  const digits = number.exec(text)?.[1].replace(/[ -]/g, "");
  if (digits && digits.length <= 16) return "tel:" + digits;
  if (!/^(?:https?:\/\/|www\.)[^/\s?#]/i.test(text) || /\s/.test(text))
    return null;
  const value = /^www\./i.test(text) ? "https://" + text : text;
  let url: URL;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (
    url.username ||
    url.password ||
    !/^https?:$/.test(url.protocol) ||
    !url.hostname ||
    url.hostname.includes("..") ||
    /^www\.?$/i.test(url.hostname)
  )
    return null;
  return url.href;
}

const dates = /\d{4}-\d\d-\d\d/;
const time = /(?:[01]\d|2[0-3]):[0-5]\d(?::[0-5]\d)?/;
const money = /(?:USD|EUR|BRL|GBP|CAD|R\$|€|£)[ \u00a0]?\d{1,12}[.,]\d{2}/;
const web = /(?:https?:\/\/|www\.)[^\s<>"'`]+/;
const candidates = new RegExp(
  "(?<![\\p{L}\\p{N}_@/])(?:" +
    [web, email, record, phone, id, dates, time, money]
      .map((x) => x.source)
      .join("|") +
    ")(?![\\p{L}\\p{N}_@/])",
  "giu",
);

const pairs: Record<string, string> = { ")": "(", "]": "[", "}": "{" };

// Keep paired punctuation, such as the parentheses in a wiki article URL.
function trimWeb(value: string) {
  const counts: Record<string, number> = {};
  for (const char of value) counts[char] = (counts[char] ?? 0) + 1;
  let end = value.length;
  while (end) {
    const last = value[end - 1];
    const open = pairs[last];
    if (
      !/[.,;:!?*]/.test(last) &&
      !(open && counts[last] > (counts[open] ?? 0))
    )
      break;
    counts[last]--;
    end--;
  }
  return value.slice(0, end);
}

export function* recognizedText(text: string) {
  for (const match of text.matchAll(candidates)) {
    const start = match.index;
    const value = /^(?:https?:|www\.)/i.test(match[0])
      ? trimWeb(match[0])
      : match[0];
    const next = text.slice(start + value.length, start + value.length + 2);
    if (value.startsWith("+") && /^[ -]\d/.test(next)) continue;
    if (value.startsWith("/") && /^[?#-]/.test(next)) continue;
    const target = linkTarget(value);
    if (target) yield { start, value, target, kind: "link" } as const;
    else if (/^(?:https?:|www\.)/i.test(value)) continue;
    else if (id.test(value)) yield { start, value, kind: "id" } as const;
    else if (money.test(value) && !/^[.,]\d/.test(next))
      yield { start, value, kind: "money" } as const;
    else if (dates.test(value)) {
      const parsed = new Date(value + "T00:00:00Z");
      if (!Number.isNaN(+parsed) && parsed.toISOString().startsWith(value))
        yield { start, value, kind: "time" } as const;
    } else if (time.test(value) && !/^:\d/.test(next))
      yield { start, value, kind: "time" } as const;
  }
}
