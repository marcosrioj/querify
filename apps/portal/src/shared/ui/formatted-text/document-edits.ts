import type { MarkedToken, Token, Tokens } from "marked";
import { fieldRows } from "./analysis";

export type Span = { start: number; end: number };
type ListItemSpan = Span & { prefix: number; continuations: number[] };
type Fields = NonNullable<ReturnType<typeof fieldRows>>;

export function replaceSpan(text: string, span: Span, value: string) {
  return text.slice(0, span.start) + value + text.slice(span.end);
}

// In a loose list Marked puts the checkbox inside the leading paragraph.
export function itemCheckbox(item: Tokens.ListItem) {
  const child = item.tokens[0];
  const box = child?.type === "paragraph" ? child.tokens?.[0] : child;
  return box?.type === "checkbox" ? box : undefined;
}

// Keep the separators between items (including blank lines) in their original
// positions. Each item moves together with its continuation lines and children.
export function moveItem(
  text: string,
  rows: ListItemSpan[],
  from: number,
  to: number,
) {
  if (from === to || !rows[from] || !rows[to]) return text;
  const items = rows.slice();
  items.splice(to, 0, items.splice(from, 1)[0]);
  let result = "";
  let cursor = 0;
  rows.forEach(({ start, end, prefix }, i) => {
    result += text.slice(cursor, start);
    // E.g. moving item 9 to position 10 adds a column to the marker. Shift
    // continuation indentation too, or a nested list may become a sibling.
    const item = items[i];
    const delta = prefix - item.prefix;
    let at = item.start;
    if (delta) {
      const pad = " ".repeat(Math.abs(delta));
      for (const line of item.continuations) {
        result += text.slice(at, line);
        if (delta > 0) result += pad;
        at = delta < 0 && text.startsWith(pad, line) ? line + pad.length : line;
      }
    }
    result += text.slice(at, item.end);
    cursor = end;
  });
  return result + text.slice(cursor);
}

// Marked removes indentation, quote prefixes and other delimiters when
// descending into a block. Match within the enclosing physical line only.
// If the lexer synthesized ambiguous content, leave that branch read-only.
function project(raw: string, positions: number[], body: string) {
  if (raw === body) return positions;
  const result: number[] = [];
  let cursor = 0;
  for (const line of body.split("\n")) {
    const newline = raw.indexOf("\n", cursor);
    const original = raw.slice(cursor, newline < 0 ? raw.length : newline);
    const start = original.indexOf(line);
    if (start < 0 || (line && start !== original.lastIndexOf(line))) return;
    for (let i = 0; i < line.length; i++)
      result.push(positions[cursor + start + i]);
    if (result.length === body.length) return result;
    if (newline < 0) return;
    result.push(positions[newline]);
    cursor = newline + 1;
  }
  return result;
}

export function indexDocument(text: string, tokens: Token[]) {
  const markers = new Map<Token, number>();
  const lists = new Map<Token, ListItemSpan[]>();
  const values = new Map<Token | Fields[number], Span>();
  const fields = new Map<Token, Fields>();

  function list(token: Tokens.List, positions: number[]) {
    let cursor = 0;
    const rows: ListItemSpan[] = [];
    for (const item of token.items) {
      // The pasted-list extension adds or substitutes a virtual dash.
      const first = token.raw[cursor];
      const raw =
        first === "["
          ? item.raw.slice(2)
          : /[•◦▪]/.test(first)
            ? first + item.raw.slice(1)
            : item.raw;
      if (!raw || !token.raw.startsWith(raw, cursor)) return;
      const at = positions.slice(cursor, cursor + raw.length);
      cursor += raw.length;
      const end = raw.replace(/\n+$/, "").length;
      // Keep ordered-list numbers attached to the slot.
      const prefix = token.ordered ? /^ *\d+[.)]/.exec(raw)?.[0].length : 0;
      if (prefix == null || !end || end < prefix) return;
      const last = at[end - 1] + 1;
      rows.push({
        start: prefix === end ? last : at[prefix],
        end: last,
        prefix,
        continuations: token.ordered
          ? Array.from(raw.matchAll(/\n(?=[ \t]*\S)/g), (m) => at[m.index + 1])
          : [],
      });

      if (item.task) {
        const box = itemCheckbox(item);
        const match =
          /^[ \t]*(?:(?:[-+*•◦▪]|\d+[.)])[ \t]+)?(\[[ xX]\])([ \t]+)/.exec(raw);
        if (box && match) {
          const content = match[0].length;
          const marker = content - match[2].length - 3;
          const position = at[marker + 1];
          if (
            text.slice(position - 1, position + 2) === match[1] &&
            (text[position] !== " ") === box.checked
          )
            markers.set(box, position);
          // The lexer collapses spaces or tabs after the checkbox to one space.
          visit(
            box.raw + raw.slice(content),
            at.slice(marker, marker + box.raw.length).concat(at.slice(content)),
            item.tokens,
          );
          continue;
        }
      }
      visit(raw, at, item.tokens);
    }
    if (rows.length > 1 && !token.raw.slice(cursor).trim())
      lists.set(token, rows);
  }

  function paragraph(token: Tokens.Paragraph, at: number[]) {
    const rows = fieldRows(token.tokens);
    if (!rows) return;
    fields.set(token, rows);
    const lines = token.raw.split("\n");
    if (
      lines.length !== rows.length &&
      !(lines.length === rows.length + 1 && !lines.at(-1))
    )
      return;
    let offset = 0;
    for (const row of rows) {
      const line = lines.shift()!;
      const prefix = line
        .trimStart()
        .slice(row.name.length)
        .match(/^[ \t]*[=:][ \t]*/);
      if (!prefix || !line.trimStart().startsWith(row.name)) return;
      const start =
        offset +
        line.length -
        line.trimStart().length +
        row.name.length +
        prefix[0].length;
      const end = offset + line.trimEnd().length;
      offset += line.length + 1;
      if (start >= end || row.tokens.some((t) => t.type === "json")) continue;
      const span = { start: at[start], end: at[end - 1] + 1 };
      values.set(row, span);
      // fieldRows splits the leading text token to remove the label.
      const first = row.tokens[0];
      if (first?.type === "text") {
        const start =
          span.start - (first.raw.length - first.raw.trimStart().length);
        if (!text.startsWith(first.raw, start)) continue;
        values.set(first, {
          start,
          end: start + first.raw.length,
        });
      }
    }
  }

  function visit(raw: string, positions: number[], children: Token[]) {
    const body = children.map((child) => child.raw).join("");
    const source = project(raw, positions, body);
    if (!source) return;
    let cursor = 0;
    for (const token of children) {
      const child = token as MarkedToken;
      const at = source.slice(cursor, cursor + child.raw.length);
      cursor += child.raw.length;
      if (!at.length) continue;
      switch (child.type) {
        case "list":
          list(child, at);
          break;
        case "text":
          if (child.tokens) visit(child.raw, at, child.tokens);
          else if (text.slice(at[0], at[at.length - 1] + 1) === child.text)
            values.set(child, { start: at[0], end: at[at.length - 1] + 1 });
          break;
        case "paragraph":
          paragraph(child, at);
          visit(child.raw, at, child.tokens);
          break;
        case "heading":
        case "blockquote":
        case "strong":
        case "em":
        case "del":
          visit(child.raw, at, child.tokens);
          break;
      }
    }
  }

  // Retain original UTF-16 positions through Marked's newline normalization.
  const offsets: number[] = [];
  for (let i = 0; i < text.length; i++) {
    offsets.push(i);
    if (text[i] === "\r" && text[i + 1] === "\n") i++;
  }
  visit(text.replace(/\r\n?/g, "\n"), offsets, tokens);
  return { markers, lists, values, fields };
}
