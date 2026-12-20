import test from "node:test";
import assert from "node:assert/strict";
import {
  analyze,
  blockSource,
  tableData,
} from "../src/shared/ui/formatted-text/analysis";
import {
  delimitedRows,
  alignedRows,
} from "../src/shared/ui/formatted-text/tables";
import {
  linkTarget,
  recognizedText,
} from "../src/shared/ui/formatted-text/links";

test("handles simple text, mixed and broken literals without requiring a markup mode", () => {
  assert.equal(analyze("你好 🇧🇷\r\nNo change.\n\nمرحبا").kind, "plain");
  assert.equal(analyze("Citing [12] or using [a label]").kind, "plain");
  assert.equal(analyze("[12](https://example.test)").kind, "document");
  assert.equal(analyze('  [1,-0,{"nested":true}]\n').kind, "json");
  assert.equal(analyze('{"x":"**untouched**",}').kind, "raw");
  assert.equal(analyze('a {"n": 1} and [1,2] end').kind, "document");
});

test("recovers original line endings, duplicate blocks and indentation after lexing", () => {
  const first = '{\r\n  "x": 1\r\n}';
  const second = '{\n "x": 1\n}';
  const token = '{\n"x": 1\n}';
  const source = blockSource("A " + first + " B " + second);
  assert.equal(source(token, token), first);
  assert.equal(source(token, token), second);
  assert.equal(blockSource("A\rB")("A\nB", "A\nB"), "A\rB");
});

test("caps size, density, depth, table dimensions and number of panels before rendering", () => {
  for (const s of [
    "# heading\n" + "a".repeat(33000),
    "*".repeat(3000),
    "> ".repeat(40) + "Test",
    "[]\n\n".repeat(25),
    "\n".repeat(1250),
    "a ".repeat(135000),
  ])
    assert.equal(analyze(s).kind, "raw");
  assert.equal(analyze('["' + "x".repeat(33000) + '"]').kind, "json");
  assert.equal(delimitedRows("a,b\n".repeat(501)), null);
  assert.equal(delimitedRows(("a,".repeat(21) + "b\n").repeat(3)), null);
});

test("reads literal, quoted, escaped and multiline cells and leaves uncertain shapes alone", () => {
  assert.deepEqual(
    delimitedRows('a,b\n"one,two","line 1\nline 2"\n"say ""yes""",42'),
    [
      ["a", "b"],
      ["one,two", "line 1\nline 2"],
      ['say "yes"', "42"],
    ],
  );
  assert.deepEqual(tableData("i\tj\n1\t 2\n3\t4"), {
    label: "TSV",
    rows: [
      ["i", "j"],
      ["1", " 2"],
      ["3", "4"],
    ],
  });
  assert.equal(delimitedRows("name,v\nfoo,1"), null);
  assert.equal(delimitedRows("name,v\nfoo,1", "csv")?.length, 2);
  assert.deepEqual(alignedRows("Name   Qty\nAlpha  102\nBeta   200")?.[1], [
    "Alpha",
    "102",
  ]);
  assert.equal(alignedRows("Name   Qty\nAlpha   102\nBeta   200"), null);
  for (const text of [
    "The color, blue\nThe day, today\nThe lake, here",
    "x,y\n1,2\n3,4,5",
    'x,y\n"open,2\n3,4',
    "a,b\n**1**,2\n3,4",
    "a,b\n1,2\nno separator",
  ])
    assert.equal(tableData(text), null);
});

test("allows only validated destinations and known detail routes", () => {
  const id = "22222222-3333-4444-5555-666666666666";
  for (const path of [
    "planning/tasks",
    "planning/events",
    "questions",
    "answers",
  ]) {
    const target = "/app/" + path + "/" + id;
    assert.equal(linkTarget(target), target);
    assert.equal(linkTarget(target + "/edit"), null);
    assert.equal(linkTarget(target + "?tenantId=123"), null);
  }
  assert.equal(
    linkTarget("www.example.com/help"),
    "https://www.example.com/help",
  );
  assert.equal(
    linkTarget("test+reader@example.org"),
    "mailto:test+reader@example.org",
  );
  assert.equal(linkTarget("tel:+1 202-555-0142"), "tel:+12025550142");
  for (const unsafe of [
    "javascript:alert(1)",
    "JaVaScript:1",
    "data:text/plain,bad",
    "vbscript:msgbox(1)",
    "file:///x",
    "//bad.com",
    "/app/settings",
    "/app/questions/no-id",
    "mailto:a@b.test?bcc=x@bad.com",
    "tel:1234",
    "tel:+1234567890123456",
    "https://user:pass@bad.com",
    "https://foo.test\\@other.host",
    "https://a\u202eb.test",
    "https:///a",
    "https://user\nname.com",
    "www.",
    "ftp://host.test",
    "https://example.test/" + "x".repeat(2048),
  ])
    assert.equal(linkTarget(unsafe), null, unsafe);
});

test("conservative automatic links, balanced punctuation and unambiguous semantic values", () => {
  const text =
    "(https://example.com/a_(b)). www.example.org, me@example.org. +1 202-555-0142  •  2024-02-29 at 09:15, BRL 49,90 22222222-3333-4444-5555-666666666666";
  const parts = [...recognizedText(text)];
  assert.deepEqual(
    parts.map((x) => x.kind),
    ["link", "link", "link", "link", "time", "time", "money", "id"],
  );
  assert.equal(parts[0].value, "https://example.com/a_(b)");
  assert.equal(parts[3].target, "tel:+12025550142");
  assert.deepEqual(
    [
      ...recognizedText(
        "04/05/06 2025-02-29 25:63 $9.99 123456 +1234 user@localhost 123-4567",
      ),
    ],
    [],
  );
});
