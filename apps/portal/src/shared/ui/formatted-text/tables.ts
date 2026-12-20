// Outside a labelled fence, leave ambiguous paragraphs to the Markdown reader.
function looksLikeData(rows: string[][], text: string) {
  const [header, ...body] = rows;
  const column = /^\p{L}[\p{L}\p{M}\p{N}_ -]{0,47}$/u;
  if (body.length < 2 || !header.every((name) => column.test(name.trim())))
    return false;
  if (/[{}[\]|`<>*~]|^ *(?:[-+#]|\d+[.)])\s/m.test(text)) return false;
  return (
    /[\t"]/.test(text) ||
    rows.every((row) => row.every((value) => !/\s/.test(value))) ||
    body.every((row) =>
      row.some((value) => /^[+-]?\d+(?:\.\d+)?%?$/.test(value.trim())),
    )
  );
}

/** The first row supplies column headings. Never convert or trim cell values. */
export function delimitedRows(
  text: string,
  format?: "csv" | "tsv",
  onField?: (raw: string, separator: string) => void,
): string[][] | null {
  if (text.length > 32_768) return null;
  const separator =
    format === "tsv" || (!format && text.includes("\t")) ? "\t" : ",";
  if (!text.includes(separator)) return null;

  // Match at the current position only. A quoted field can span lines and
  // escape a quote by doubling it. A closing quote must end the field.
  const field = new RegExp(
    `(?:"((?:[^"]|"")*)"|([^"${separator}\r\n]*))(${separator}|\r\n?|\n|$)`,
    "y",
  );
  const rows: string[][] = [];
  let row: string[] = [];
  for (;;) {
    const match = field.exec(text);
    if (!match) return null;
    const [, quoted, plain, end] = match;
    // Retain original quoting and line endings for edits to adjacent cells.
    onField?.(match[0].slice(0, match[0].length - end.length), end);
    row.push(plain ?? quoted.replaceAll('""', '"'));
    if (row.length > 20) return null;
    if (end === separator) continue;

    if (row.length < 2 || (rows.length && row.length !== rows[0].length))
      return null;
    rows.push(row);
    if (rows.length * row.length > 1000) return null;
    if (field.lastIndex === text.length) break;
    row = [];
  }
  if (rows.length < 2 || (!format && !looksLikeData(rows, text))) return null;
  return rows;
}

// Infer a fixed-width table only if the same column boundaries occur in
// every row. A couple of spaces in a sentence are not sufficient evidence.
export function alignedRows(text: string) {
  const lines = text.split(/\r?\n/);
  if (lines.length < 3 || lines.length > 500 || !/\S {2,}\S/.test(lines[0]))
    return null;
  const offsets = (line: string) =>
    Array.from(
      line.matchAll(/(?<! ) {2,}(?=\S)/g),
      (m) => m.index + m[0].length,
    ).join();
  const boundaries = offsets(lines[0]);
  const header = lines[0].split(/ {2,}/);
  if (
    header.length > 20 ||
    header.length * lines.length > 1000 ||
    header.some((name) => !/^\p{L}[\p{L}\p{M}\p{N}_ -]{0,47}$/u.test(name)) ||
    lines.some(
      (line) =>
        offsets(line) !== boundaries ||
        /[|\t]/.test(line) ||
        line.endsWith("  "),
    )
  )
    return null;
  return lines.map((line) => line.split(/ {2,}/));
}
