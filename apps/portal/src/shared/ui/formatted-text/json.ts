export const MAX_JSON_LENGTH = 256 * 1024;
const MAX_DEPTH = 32;
const MAX_VALUES = 10_000;
const MAX_COLUMNS = 20;

export type JsonScalar = {
  kind: "string" | "number" | "boolean" | "null";
  raw: string;
};
export type JsonGroup = {
  kind: "object" | "array";
  valueCount: number;
  children: { key?: string; value: JsonValue }[];
};
type JsonValue = JsonScalar | JsonGroup;

// Keep ordered entries and original lexemes. Native parsing only validates the
// grammar, as using the resulting object would lose duplicates and precision.
function readPrefix(source: string) {
  if (source[0] !== "{" && source[0] !== "[") return null;
  const text = source.slice(0, MAX_JSON_LENGTH);
  const tokens =
    /[ \r\n\t]*("(?:[^"\\]|\\.)*"|[{}[\],:]|[-.\deE+]+|true|false|null)/y;
  const stack: JsonGroup[] = [];
  let count = 0;
  let key: string | undefined;
  while (true) {
    const token = tokens.exec(text)?.[1];
    if (!token) return null;
    if (token === ":" || token === ",") continue;
    if (token === "}" || token === "]") {
      const group = stack.pop();
      if (!group || (group.kind === "object") !== (token === "}")) return null;
      const container = stack.at(-1);
      if (container) {
        container.valueCount += group.valueCount;
        continue;
      }
      const raw = text.slice(0, tokens.lastIndex);
      try {
        JSON.parse(raw);
        return { raw, group };
      } catch {
        return null;
      }
    }

    const parent = stack.at(-1);
    if (parent?.kind === "object" && key === undefined) {
      if (token[0] !== '"') return null;
      key = token;
      continue;
    }
    if (++count > MAX_VALUES) return null;
    let value: JsonValue;
    if (token === "{" || token === "[") {
      if (stack.length >= MAX_DEPTH) return null;
      value = {
        kind: token === "{" ? "object" : "array",
        children: [],
        valueCount: 1,
      };
      stack.push(value);
    } else {
      const kind =
        token[0] === '"'
          ? "string"
          : token === "null"
            ? "null"
            : token === "true" || token === "false"
              ? "boolean"
              : "number";
      value = { kind, raw: token };
      if (parent) parent.valueCount++;
    }
    parent?.children.push({ key, value });
    key = undefined;
  }
}

export function jsonPrefix(text: string): string | null {
  return readPrefix(text)?.raw ?? null;
}

export function parseJson(raw: string): JsonGroup | null {
  if (raw.length > MAX_JSON_LENGTH) return null;
  const text = raw.replace(/^[ \r\n\t]+/, "");
  const result = readPrefix(text);
  if (!result || /[^ \r\n\t]/.test(text.slice(result.raw.length))) return null;
  return result.group;
}

export function formatJson(value: JsonValue, indent = ""): string {
  if ("raw" in value) return value.raw;
  const [start, end] = value.kind === "object" ? "{}" : "[]";
  if (!value.children.length) return start + end;
  const deeper = indent + "  ";
  const lines = value.children.map(
    ({ key, value }) =>
      deeper + (key ? key + ": " : "") + formatJson(value, deeper),
  );
  return start + "\n" + lines.join(",\n") + "\n" + indent + end;
}

export function jsonTable(group: JsonGroup) {
  if (group.kind !== "array" || !group.children.length) return null;
  const headers: string[] = [];
  const columns = new Map<string, number>();
  const rows: JsonScalar[][] = [];
  for (const { value: record } of group.children) {
    if (record.kind !== "object") return null;
    const size = record.children.length;
    if (!size || size > MAX_COLUMNS || (rows.length && size !== headers.length))
      return null;
    const row: JsonScalar[] = [];
    for (const { key, value } of record.children) {
      if (!key || !("raw" in value)) return null;
      // Escaped and unescaped spellings may denote the same property.
      const name: string = JSON.parse(key);
      if (!rows.length && !columns.has(name)) {
        columns.set(name, headers.length);
        headers.push(key);
      }
      const index = columns.get(name);
      if (index === undefined || row[index]) return null;
      row[index] = value;
    }
    rows.push(row);
  }
  return { headers, rows };
}
