import type { MarkedToken, Token } from "marked";
import { analyze, tableCheckbox, tableData } from "./analysis";
import { delimitedRows } from "./tables";

export type TableLocation = { text: string; tokens: Token[]; token: Token };
export type TableChange =
  | { kind: "toggle"; row: number; column: number }
  | { kind: "edit"; row: number; column: number; value: string }
  | { kind: "add"; values: string[] }
  | { kind: "remove"; row: number }
  | { kind: "reorder"; order: number[] };

export type TableSort = {
  column: number;
  direction: "ascending" | "descending";
};

export function visibleRows(
  values: string[][],
  query: string,
  sort?: TableSort,
  language?: string,
) {
  const filter = query.trim().toLocaleLowerCase(language);
  const rows = values
    .slice(1)
    .map((_, index) => index + 1)
    .filter(
      (i) =>
        !filter ||
        values[i].some((cell) =>
          cell.toLocaleLowerCase(language).includes(filter),
        ),
    );
  if (!sort) return rows;
  const { column, direction } = sort;
  const sign = direction === "ascending" ? 1 : -1;
  const collator = new Intl.Collator(language, {
    numeric: true,
    sensitivity: "base",
  });
  // Compare decimals as numbers only when the whole column is numeric.
  // Display, clipboard and writes always keep the original strings.
  const numeric = values
    .slice(1)
    .every((row) =>
      /^[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?$/.test(row[column]),
    );
  return rows.sort((a, b) => {
    const left = values[a][column],
      right = values[b][column];
    const diff = numeric ? Number(left) - Number(right) : 0;
    return sign * (diff || collator.compare(left, right));
  });
}

// Split only at unescaped delimiters. Keep outer pipes and padding out of
// the editable value so a single edit never rewrites adjacent cells.
function markdownRow(line: string) {
  const parts: string[] = [];
  let start = 0;
  for (
    let end = line.indexOf("|");
    end >= 0;
    end = line.indexOf("|", end + 1)
  ) {
    let escapeStart = end;
    while (line[escapeStart - 1] === "\\") escapeStart--;
    if ((end - escapeStart) % 2) continue;
    parts.push(line.slice(start, end));
    start = end + 1;
  }
  parts.push(line.slice(start));
  const before = parts[0].trim() ? "" : parts.shift() + "|";
  const after = parts.length && !parts.at(-1)!.trim() ? "|" + parts.pop() : "";
  return { before, after, cells: parts };
}

function tableValues(token: MarkedToken) {
  if (token.type === "table")
    return [token.header, ...token.rows].map((row) =>
      row.map((cell) => cell.text),
    );
  if (token.type === "code")
    return tableData(
      token.text,
      token.lang === "data"
        ? undefined
        : token.lang?.split(/\s/)[0].toLowerCase(),
    )?.rows;
}

// Locate only a proven top-level table. Searching by content would let an
// earlier fenced example or an identical table receive another table's edit.
export function editableTable(
  { text, tokens, token: candidate }: TableLocation,
  values: string[][],
) {
  const token = candidate as MarkedToken;
  const index = tokens.indexOf(token);
  if (index < 0 || (token.type !== "table" && token.type !== "code")) return;
  const markdown = token.type === "table";
  const content = (markdown ? token.raw : token.text).replace(/\n+$/, "");
  const offset = token.raw.startsWith(content)
    ? 0
    : token.raw.indexOf(content, token.raw.indexOf("\n") + 1);
  const prefix = tokens
    .slice(0, index)
    .map((t) => t.raw)
    .join("");
  if (
    offset < 0 ||
    !text.replace(/\r\n?/g, "\n").startsWith(prefix + token.raw)
  )
    return;
  const from = prefix.length + offset;
  let start = 0;
  for (let i = 0; i < from; i++)
    start += text.startsWith("\r\n", start) ? 2 : 1;
  let end = start;
  for (let i = 0; i < content.length; i++)
    end += text.startsWith("\r\n", end) ? 2 : 1;

  const original = text.slice(start, end);
  const endings: string[] = [];
  const rows: { before: string; after: string; cells: string[] }[] = [];
  let separator = "|";
  let alignment = "";
  let minimum = 0;
  if (markdown) {
    const lines = original.split(/\r\n?|\n/);
    endings.push(...(original.match(/\r\n?|\n/g) ?? []));
    alignment = lines.splice(1, 1)[0];
    rows.push(...lines.map(markdownRow));
  } else {
    const language = token.lang?.split(/\s/)[0].toLowerCase();
    const format =
      language === "csv" || language === "tsv" ? language : undefined;
    separator =
      format === "tsv" || (!format && original.includes("\t")) ? "\t" : ",";
    minimum = format ? 1 : 2;
    let cells: string[] = [];
    if (
      !delimitedRows(original, format, (field, delimiter) => {
        cells.push(field);
        if (delimiter === separator) return;
        rows.push({ before: "", after: "", cells });
        if (delimiter) endings.push(delimiter);
        cells = [];
      })
    )
      return; // Fixed-width tables are view-only.
  }
  if (rows.length !== values.length || !endings.length) return;
  const width = values[0].length;
  const encode = (value: string, previous = "") => {
    if (markdown) {
      const trimmed = previous.trim();
      const left = previous.length - previous.trimStart().length;
      return (
        previous.slice(0, left) +
        value.trim().replaceAll("|", "\\|") +
        previous.slice(left + trimmed.length)
      );
    }
    if (
      previous.startsWith('"') ||
      (minimum === 2 && /\s/.test(value)) ||
      value.includes(separator) ||
      /["\n\r]/.test(value)
    )
      return '"' + value.replace(/\n/g, endings[0]).replaceAll('"', '""') + '"';
    return value;
  };

  function change(action: TableChange) {
    const lines = rows.map(
      (row) => row.before + row.cells.join(separator) + row.after,
    );
    const expected = values.map((row) => row.slice());
    switch (action.kind) {
      case "toggle": {
        const { row, column } = action;
        if (token.type !== "table") return;
        const cell = token.rows[row - 1]?.[column];
        const box = cell && tableCheckbox(cell);
        const raw = rows[row]?.cells[column];
        if (!box || !raw) return;
        // Replace a single character in the original cell, without padding
        // short rows or re-encoding pipes and whitespace in the label.
        const at = raw.length - raw.trimStart().length + box.offset;
        if (raw[at] !== cell.text[box.offset]) return;
        const { before, after, cells } = rows[row];
        const parts = cells.slice();
        parts[column] = raw.slice(0, at) + box.next + raw.slice(at + 1);
        lines[row] = before + parts.join(separator) + after;
        expected[row][column] =
          cell.text.slice(0, box.offset) +
          box.next +
          cell.text.slice(box.offset + 1);
        break;
      }
      case "edit": {
        const { row, column, value } = action;
        if (
          !rows[row] ||
          column < 0 ||
          column >= width ||
          (markdown && /[\r\n]/.test(value))
        )
          return;
        const nextValue = markdown ? value.trim() : value;
        if (nextValue === expected[row][column]) return text;
        const { before, after, cells } = rows[row];
        const parts = cells.slice();
        while (parts.length < width) parts.push("");
        parts[column] = encode(value, parts[column]);
        // Clearing the first cell without an outer pipe would move all
        // remaining cells one column to the left.
        const prefix = markdown && !before && !parts[0].trim() ? "|" : before;
        const suffix =
          markdown && !after && !parts.at(-1)!.trim() ? "|" : after;
        lines[row] = prefix + parts.join(separator) + suffix;
        expected[row][column] = nextValue;
        break;
      }
      case "add": {
        if (
          action.values.length !== width ||
          (markdown && action.values.some((v) => /[\r\n]/.test(v)))
        )
          return;
        const parts = action.values.map((v) => encode(v));
        lines.push(
          markdown ? "| " + parts.join(" | ") + " |" : parts.join(separator),
        );
        expected.push(
          markdown ? action.values.map((v) => v.trim()) : action.values,
        );
        break;
      }
      case "remove":
        if (
          action.row <= 0 ||
          !lines[action.row] ||
          lines.length - 1 <= minimum
        )
          return;
        lines.splice(action.row, 1);
        expected.splice(action.row, 1);
        break;
      case "reorder": {
        const order = action.order;
        if (
          order.length !== rows.length - 1 ||
          new Set(order).size !== order.length ||
          order.some((i) => !i || !rows[i])
        )
          return;
        lines.splice(1, order.length, ...order.map((i) => lines[i]));
        expected.splice(1, order.length, ...order.map((i) => expected[i]));
      }
    }
    if (markdown) lines.splice(1, 0, alignment);
    const replacement = lines
      .map((line, i) => (i ? (endings[i - 1] ?? endings[0]) : "") + line)
      .join("");
    const next = text.slice(0, start) + replacement + text.slice(end);
    // Reject edits that would reclassify a block, change its width, inject
    // extra rows or otherwise fail a round-trip through the bounded parser.
    const parsed = analyze(next);
    if (
      parsed.kind !== "document" ||
      parsed.tokens.length !== tokens.length ||
      parsed.tokens[index].type !== token.type ||
      JSON.stringify(tableValues(parsed.tokens[index] as MarkedToken)) !==
        JSON.stringify(expected)
    )
      return;
    if (action.kind === "toggle") {
      // A reference definition elsewhere can make [x] resolve to a link.
      const table = parsed.tokens[index] as MarkedToken;
      if (
        table.type !== "table" ||
        !tableCheckbox(table.rows[action.row - 1][action.column])
      )
        return;
    }
    return next;
  }

  return {
    change,
    canRemove: rows.length - 1 > minimum,
    canAdd: (rows.length + 1) * width <= 1000,
    markdown,
  };
}
