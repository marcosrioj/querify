import assert from "node:assert/strict";
import { test } from "node:test";
import { analyze, tableData } from "../src/shared/ui/formatted-text/analysis";
import {
  editableTable,
  visibleRows,
} from "../src/shared/ui/formatted-text/table-actions";

function read(text: string, occurrence = 0) {
  const result = analyze(text);
  assert.equal(result.kind, "document");
  const { tokens } = result;
  const token = tokens.filter(
    (t) =>
      t.type === "table" ||
      (t.type === "code" && ["csv", "tsv", "data"].includes(t.lang)),
  )[occurrence];
  assert.ok(token);
  const values =
    token.type === "table"
      ? [token.header, ...token.rows].map((row) => row.map((cell) => cell.text))
      : tableData(token.text, token.lang === "data" ? undefined : token.lang)!
          .rows;
  const source = { text, tokens, token };
  return { values, source, editor: editableTable(source, values) };
}

test("table filtering + natural sorting preserve source indexes and exclude headers", () => {
  const values = [
    ["key", "amount"],
    ["Beta 12", "1.10"],
    ["beta 2", "1.9"],
    ["Alpha", "-2"],
    ["Alpha", "1.10"],
  ];
  const original = structuredClone(values);
  assert.deepEqual(
    visibleRows(values, "BeTa", { column: 0, direction: "ascending" }),
    [2, 1],
  );
  assert.deepEqual(
    visibleRows(values, "", { column: 1, direction: "ascending" }),
    [3, 1, 4, 2],
  );
  assert.deepEqual(
    visibleRows(values, "", { column: 1, direction: "descending" }),
    [2, 1, 4, 3],
  );
  assert.deepEqual(visibleRows(values, "key"), []);
  assert.deepEqual(visibleRows(values, ""), [1, 2, 3, 4]);
  assert.deepEqual(values, original);
});

const pipeTable = [
  "| **Name** | Value |",
  "| :-- | --: |",
  "| Zeta |  1.2300   |",
  "| A\\|B | 90071992547409990 |",
].join("\r\n");

test("table ticks preserve short rows, padding, other markers and escaped pipes", () => {
  const table = [
    "| First | Second | Third |",
    "| --- | :---: | ---: |",
    "| [x] |  - [ ] **A\\|B**  |",
    "| [X] | ☑️ | ☐ Review |",
  ].join("\r\n");
  const prefix = "# 👋\n\n" + table + "\r\n\r\n";
  const tail = "\n\nOriginal [ ]\r\n";
  const { editor } = read(prefix + table + tail, 1);
  assert.ok(editor);
  for (const [row, column, from, to] of [
    [1, 0, "[x]", "[ ]"],
    [1, 1, "- [ ]", "- [x]"],
    [2, 0, "[X]", "[ ]"],
    [2, 1, "☑️", "☐️"],
    [2, 2, "☐", "☑"],
  ] as const)
    assert.equal(
      editor.change({ kind: "toggle", row, column }),
      prefix + table.replace(from, to) + tail,
    );
});

test("unchecked table boxes do not consume the JSON panel budget", () => {
  const table = "| Item | Done |\n| --- | --- |\n" + "| A | [ ] |\n".repeat(40);
  const action = { kind: "toggle", row: 40, column: 1 } as const;
  const checked = read(table).editor?.change(action);
  assert.equal(checked, table.replace(/\[ \] \|\n$/, "[x] |\n"));
  assert.equal(read(checked).editor?.change(action), table);
});

test("headers, code, links, prose and non-Markdown cells cannot be toggled", () => {
  const table = [
    "| Item | [ ] |",
    "| --- | --- |",
    "| Link | [x](https://example.org) |",
    "| Code | `[ ]` |",
    "| Escaped | \\[x] |",
    "| Text | Part [x] |",
    "| JSON | [] |",
    "| Reference | [x] |",
    "| Would become a reference | [ ] |",
    "",
    "[x]: https://example.org",
  ].join("\n");
  const { editor, values } = read(table);
  assert.ok(editor);
  for (let row = 0; row < values.length; row++)
    assert.equal(editor.change({ kind: "toggle", row, column: 1 }), undefined);
  const csv = read("```csv\nName,Done\nA,[x]\n```").editor;
  assert.ok(csv);
  assert.equal(csv.change({ kind: "toggle", row: 1, column: 1 }), undefined);
});

test("edit only the selected table, leaving fenced examples, mixed newlines, literals and padding intact", () => {
  const prefix =
    "# Test 👋\n\n```text\n" + pipeTable + "\n```\n\n" + pipeTable + "\r\n\r\n";
  const tail = '\n\nJSON {"a":1,"a":2}\r\n';
  const { editor } = read(prefix + pipeTable + tail, 1);
  assert.ok(editor);
  assert.equal(
    editor.change({ kind: "edit", row: 1, column: 1, value: "a|b" }),
    prefix + pipeTable.replace("1.2300", "a\\|b") + tail,
  );
  assert.equal(
    editor.change({ kind: "edit", row: 0, column: 0, value: "Test" }),
    prefix + pipeTable.replace("**Name**", "Test") + tail,
  );
  assert.equal(
    editor.change({ kind: "edit", row: 2, column: 0, value: "A|B" }),
    prefix + pipeTable + tail,
  );
});

test("GFM add, remove and explicit ordering preserve alignment and final newline", () => {
  const original = pipeTable + "\r\n";
  const { editor } = read(original);
  assert.ok(editor);
  assert.equal(
    editor.change({ kind: "add", values: ["brand|new", "v2"] }),
    original + "| brand\\|new | v2 |\r\n",
  );
  assert.equal(
    editor.change({ kind: "remove", row: 1 }),
    original.replace("| Zeta |  1.2300   |\r\n", ""),
  );
  const [header, alignment, first, second] = pipeTable.split("\r\n");
  assert.equal(
    editor.change({ kind: "reorder", order: [2, 1] }),
    [header, alignment, second, first, ""].join("\r\n"),
  );
  const empty = [header, alignment].join("\r\n");
  assert.equal(
    read(empty).editor?.change({ kind: "add", values: ["abc", "1"] }),
    empty + "\r\n| abc | 1 |",
  );
  assert.equal(
    read(empty + "\r\n| abc | 1 |").editor?.change({ kind: "remove", row: 1 }),
    empty,
  );
});

test("empty edge cells in tables without outer pipes keep their column positions", () => {
  const source = "Name|Qty\n---|---\nCake|3";
  const { editor } = read(source);
  assert.ok(editor);
  assert.equal(
    editor.change({ kind: "edit", row: 1, column: 0, value: "" }),
    source.replace("Cake|3", "||3"),
  );
  assert.equal(
    editor.change({ kind: "edit", row: 1, column: 1, value: "" }),
    source.replace("Cake|3", "Cake||"),
  );
});

test("unsafe or ambiguous table transforms are declined instead of rewriting unrelated text", () => {
  const { editor, source, values } = read(pipeTable);
  assert.ok(editor);
  for (const order of [[1], [1, 1], [0, 1], [4, 3]])
    assert.equal(editor.change({ kind: "reorder", order }), undefined);
  assert.equal(
    editor.change({ kind: "edit", row: 1, column: 1, value: "two\nlines" }),
    undefined,
  );
  assert.equal(
    editor.change({ kind: "edit", row: 1, column: 1, value: "*".repeat(3200) }),
    undefined,
  );
  assert.equal(editor.change({ kind: "remove", row: 0 }), undefined);
  assert.equal(
    editableTable({ ...source, text: "changed\n" + source.text }, values),
    undefined,
  );
  assert.equal(
    editableTable({ ...source, token: { ...source.token } }, values),
    undefined,
  );
});

test("CSV/TSV editing respects quotes, multiline rows, CRLF, fences and original spelling", () => {
  const header = "Name,Qty\r\n";
  const first = '"A\r\nA","4.00"';
  const second = '"B, Example",5';
  const fence = (body: string) =>
    "intro\n\n```csv\r\n" + header + body + "\r\n```\n\nend";
  const csv = fence(first + "\r\n" + second);
  const { editor } = read(csv);
  assert.ok(editor);
  assert.equal(
    editor.change({ kind: "edit", row: 2, column: 1, value: 'foo,"bar"' }),
    csv.replace(",5", ',"foo,""bar"""'),
  );
  assert.equal(
    editor.change({ kind: "edit", row: 1, column: 1, value: "4.1" }),
    csv.replace("4.00", "4.1"),
  );
  assert.equal(
    editor.change({ kind: "add", values: ["x\ny", "6"] }),
    fence(first + "\r\n" + second + '\r\n"x\r\ny",6'),
  );
  assert.equal(editor.change({ kind: "remove", row: 1 }), fence(second));
  assert.equal(
    editor.change({ kind: "reorder", order: [2, 1] }),
    fence(second + "\r\n" + first),
  );
  const tsv = "Key\tNumber\nA\t1\nB\t2";
  const edit = read(tsv).editor;
  assert.ok(edit);
  assert.equal(
    edit.change({ kind: "edit", row: 1, column: 0, value: "A\tB" }),
    tsv.replace("A", '"A\tB"'),
  );
  assert.equal(edit.canRemove, false);
  assert.equal(edit.change({ kind: "remove", row: 1 }), undefined);
  const csvText = "Name,Team\nAlex,Green\nBea,Blue";
  assert.equal(
    read(csvText).editor?.change({
      kind: "edit",
      row: 1,
      column: 0,
      value: "Alex T.",
    }),
    csvText.replace("Alex", '"Alex T."'),
  );
});

test("fixed-width blocks are left intact while still supporting visual sorting", () => {
  const { values, editor } = read("Name    Year\nBeta    2025\nAlpha   2024");
  assert.equal(editor, undefined);
  assert.deepEqual(
    visibleRows(values, "", { column: 1, direction: "ascending" }),
    [2, 1],
  );
});
