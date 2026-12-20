import { Marked, type Token, type Tokens } from "marked";
import { jsonPrefix, MAX_JSON_LENGTH, parseJson } from "./json";
import { alignedRows, delimitedRows } from "./tables";

export const MAX_TEXT_LENGTH = 32_768;
const MAX_BLOCKS = 24;

export function tableData(text: string, language?: string) {
  if (language && language !== "csv" && language !== "tsv") return null;
  const rows = delimitedRows(
    text,
    language === "csv" || language === "tsv" ? language : undefined,
  );
  if (rows)
    return {
      rows,
      label: language?.toUpperCase() ?? (text.includes("\t") ? "TSV" : "CSV"),
    };
  const aligned = !language && alignedRows(text);
  return aligned ? { rows: aligned, label: "Table" } : null;
}

// Presentation hints only. Never deserialize YAML, expand XML entities or
// interpret tags. Ambiguous "Field: value" lines use the field renderer.
function literalLanguage(source: string) {
  if (
    /^<\?xml\s/i.test(source) ||
    /^<[a-z][\w:.-]{0,80}(?:\s[^>]*)?\/>$/i.test(source) ||
    /^<([a-z][\w:.-]{0,80})(?:\s[^>]*?)?>(?:[\s\S]*)<\/\1>\s*$/i.test(source)
  )
    return "xml";
  if (
    /^---\n[\w.-]+:(?: |\n)/.test(source) ||
    (/^[\w.-]+:/.test(source) &&
      /^[\w.-]+:\n {2,}(?:- |[\w.-]+:)/m.test(source)) ||
    /^- [\w.-]+: [^\n]+\n  [\w.-]+: /.test(source)
  )
    return "yaml";
}

function looksMalformed(text: string) {
  return /^\{\s*["']|^\[\s*(?:\{|\[|")/.test(text);
}

// Use the lexer only. The browser renders a small set of React elements and
// leaves bare addresses to LinkedText, including its existing punctuation rules.
const markdown = new Marked({
  breaks: true,
  tokenizer: {
    url() {
      return undefined;
    },
    table(source) {
      // GFM pads short rows to the header width and drops extra cells. Check
      // the size and shape before asking the default tokenizer to expand it.
      const match = this.rules.block.table.exec(source);
      if (!match) return;
      const columns = (row: string) =>
        row
          .trim()
          .replace(/^\||\|$/g, "")
          .split(/(?<!\\)\|/).length;
      const width = columns(match[2]);
      const rows = match[3]?.trimEnd().split("\n") ?? [];
      if (width > 20 || (rows.length + 1) * width > 1000) return;
      if (rows.some((row) => columns(row) > width)) return;
      return false;
    },
  },
  extensions: [
    {
      name: "pastedList",
      level: "block",
      start: (source) => source.search(/\n(?=(?:[•◦▪]|\[[ xX]\])[ \t]+\S)/),
      tokenizer(source) {
        // Standard Markdown list items parse their own checkbox markers.
        if (!this.lexer.state.top) return;
        const raw = /^(?:(?:[•◦▪]|\[[ xX]\])[ \t]+\S[^\n]*(?:\n|$))+/.exec(
          source,
        )?.[0];
        if (!raw) return;
        // Give pasted bullets and checkboxes the same semantics as Markdown.
        const bullets = raw.replace(/^[•◦▪]/gm, "-").replace(/^\[/gm, "- [");
        const [list] = this.lexer.blockTokens(bullets, []);
        return { ...list, raw };
      },
    },
    {
      name: "literalData",
      level: "block",
      tokenizer(source) {
        if (!this.lexer.state.top) return;
        const end = source.indexOf("\n\n");
        const raw = end < 0 ? source.replace(/\n$/, "") : source.slice(0, end);
        if (!raw.includes("\n") && !raw.startsWith("<")) return;
        const lang = literalLanguage(raw);
        if (lang) return { type: "code", lang, text: raw, raw };
        if (tableData(raw))
          return { type: "code", lang: "data", text: raw, raw };
      },
    },
    {
      name: "jsonBlock",
      level: "block",
      tokenizer(source) {
        // An object or array can include blank lines that split paragraphs.
        const raw = jsonPrefix(source);
        if (raw && /^[ \t]*(?:\n|$)/.test(source.slice(raw.length)))
          return { type: "code", lang: "json", text: raw, raw };
      },
    },
    {
      name: "json",
      level: "inline",
      start: (source) => source.search(/[{[]/),
      tokenizer(source, tokens) {
        if (source[0] !== "[" && source[0] !== "{") return;
        const previous = tokens.at(-1)?.raw ?? "";
        if (/(?:https?:\/\/|www\.)\S*$/i.test(previous)) return;
        const raw = jsonPrefix(source);
        if (!raw) {
          // Leave a malformed object literal intact, including any Markdown
          // inside the strings. Do not turn its fragments into inner panels.
          if (looksMalformed(source)) {
            const literal = source.split("\n", 1)[0];
            return { type: "invalid", raw: literal };
          }
          return;
        }
        // Preserve numeric citations, link labels and reference definitions.
        if (raw[0] === "[") {
          if (/^[([:]/.test(source.slice(raw.length))) return;
          if (
            /^\[\d*\]$/.test(raw) &&
            !/[:=]\s*$/.test(previous) &&
            (previous || source.length !== raw.length)
          )
            return;
        }
        return { type: "json", raw };
      },
    },
  ],
});

// Only treat a whole run of labelled lines as fields. Retain any formatting
// in the values and avoid mistaking a URL or time for a field.
export function fieldRows(tokens: Token[]) {
  const lines: Token[][] = [[]];
  for (const token of tokens) {
    if (token.type === "br") lines.push([]);
    else lines[lines.length - 1].push(token);
  }
  if (lines.length < 2) return null;

  const rows = [];
  for (const [first, ...rest] of lines) {
    if (first?.type !== "text") return null;
    const match =
      /^(\p{L}[\p{L}\p{M}\p{N} _.-]{0,47}?)(?:: +| *= *)(.*)$/u.exec(
        first.text,
      );
    if (!match || (!match[2] && !rest.length)) return null;
    if (match[2]) rest.unshift({ type: "text", raw: match[2], text: match[2] });
    rows.push({ name: match[1], tokens: rest });
  }
  return rows;
}

// GFM cells contain inline tokens, so list syntax is plain text here and
// the inline JSON extension sees an unchecked marker as an empty array.
export function tableCheckbox(cell: Tokens.TableCell) {
  if (cell.header) return;
  const match =
    /^((?:[-+*•◦▪]|\d{1,9}[.)])[ \t]+)?(?:\[([ xX])\]|([☐☑])\uFE0F?)(?:[ \t]+|$)/.exec(
      cell.text,
    );
  if (!match) return;
  const [prefix, bullet = "", mark, symbol] = match;

  // Consume just the prefix. Keep formatted labels intact and never turn
  // a resolved Markdown reference, e.g. [x], into a control.
  const tokens = cell.tokens.slice();
  let remaining = prefix.length;
  while (remaining > 0) {
    const first = tokens.shift();
    if (!first || !first.raw) return;
    if (first.type === "text") {
      if (first.raw.length > remaining) {
        const rest = first.raw.slice(remaining);
        tokens.unshift({ ...first, raw: rest, text: rest });
      }
    } else if (first.type !== "json" || first.raw !== "[ ]") return;
    remaining -= first.raw.length;
  }
  const checked = symbol ? symbol === "☑" : mark !== " ";
  return {
    checked,
    offset: bullet.length + (symbol ? 0 : 1),
    next: symbol ? (checked ? "☐" : "☑") : checked ? " " : "x",
    label: cell.text.slice(prefix.length),
    tokens,
  };
}

function checkBudget(
  tokens: Token[],
  depth = 0,
  budget = { nodes: 3000, panels: MAX_BLOCKS, cells: 1000 },
) {
  if (depth > 20) return false;
  for (const token of tokens) {
    if (--budget.nodes < 0) return false;
    if (
      (token.type === "json" ||
        token.type === "code" ||
        token.type === "table") &&
      --budget.panels < 0
    )
      return false;
    if (token.type === "list") {
      if (!checkBudget(token.items, depth + 1, budget)) return false;
    } else if (token.type === "table") {
      for (const row of [token.header, ...token.rows]) {
        if ((budget.cells -= row.length) < 0) return false;
        for (const cell of row) {
          const box = tableCheckbox(cell);
          if (box && --budget.nodes < 0) return false;
          if (!checkBudget(box?.tokens ?? cell.tokens, depth + 1, budget))
            return false;
        }
      }
    } else if (
      "tokens" in token &&
      token.tokens &&
      !checkBudget(token.tokens, depth + 1, budget)
    )
      return false;
  }
  return true;
}

// Marked normalizes newlines, including inside code. Reconnect each standalone
// block with its original source for clipboard actions. The whole document is
// always copied from the input prop, never from tokens or rendered DOM.
export function blockSource(original: string) {
  const normalized = original.replace(/\r\n?/g, "\n");
  let cursor = 0;
  const offset = (end: number) => {
    let at = 0;
    for (let i = 0; i < end; i++) {
      if (original[at] === "\r" && original[at + 1] === "\n") at++;
      at++;
    }
    return at;
  };
  return (raw: string, value: string) => {
    // Paragraph tokenization also strips indentation from continuation
    // lines. Recover it from the matching original JSON before copying.
    if (raw === value && /^[{[]/.test(value) && value.includes("\n")) {
      const unindent = (s: string) => s.replace(/\n[ \t]+/g, "\n");
      const expected = unindent(value);
      let start = normalized.indexOf(value[0], cursor);
      while (start >= 0) {
        const candidate = jsonPrefix(normalized.slice(start));
        if (candidate && unindent(candidate) === expected) {
          cursor = start + candidate.length;
          return original.slice(offset(start), offset(cursor));
        }
        start = normalized.indexOf(value[0], start + 1);
      }
    }
    const start = normalized.indexOf(raw, cursor);
    if (start < 0) return value;
    cursor = start + raw.length;
    if (original === normalized) return value;
    const index = raw.startsWith(value)
      ? 0
      : raw.indexOf(value, raw.indexOf("\n") + 1);
    if (index < 0) return value;
    return original.slice(
      offset(start + index),
      offset(start + index + value.length),
    );
  };
}

export function analyze(text: string) {
  if (text.length > MAX_JSON_LENGTH) return { kind: "raw" } as const;
  try {
    const trimmed = text.trim();
    if ((trimmed[0] === "{" || trimmed[0] === "[") && parseJson(text))
      return { kind: "json" } as const;
    if (text.length > MAX_TEXT_LENGTH) return { kind: "raw" } as const;
    if (looksMalformed(trimmed) && !jsonPrefix(trimmed))
      return { kind: "raw" } as const;
    // Restrict unusually dense markup and nesting before invoking the lexer.
    if (
      (text.match(/[{}[\]*_~`|>]/g)?.length ?? 0) > 2500 ||
      (text.match(/\n/g)?.length ?? 0) > 1200 ||
      /^(?: {0,3}>){21}|(?:\[|\{){33}/m.test(text)
    )
      return { kind: "raw" } as const;
    const tokens = markdown.lexer(text);
    if (!checkBudget(tokens)) return { kind: "raw" } as const;
    const content = tokens.filter((t) => t.type !== "space");

    if (
      !content.length ||
      content.every((t) => t.type === "def" || t.type === "html") ||
      content.every(
        (p) =>
          p.type === "paragraph" &&
          p.tokens?.every((t) => t.type === "text" || t.type === "br") &&
          !fieldRows(p.tokens),
      )
    )
      return { kind: "plain" } as const;
    return { kind: "document", tokens } as const;
  } catch {
    return { kind: "raw" } as const;
  }
}
