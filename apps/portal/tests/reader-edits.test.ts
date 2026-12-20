import test from "node:test";
import assert from "node:assert/strict";
import { analyze } from "../src/shared/ui/formatted-text/analysis";
import {
  indexDocument,
  moveItem,
  replaceSpan,
  type Span,
} from "../src/shared/ui/formatted-text/document-edits";

function mapped(text: string) {
  const doc = analyze(text);
  assert.equal(doc.kind, "document");
  return indexDocument(text, doc.tokens);
}

test("the checklist index follows the lexer across duplicate labels, nested lists and mixed line endings", () => {
  const text = [
    "# مرحبا 👋",
    "~~~\n- [ ] Same\n~~~",
    "A literal `- [ ] Same`",
    '{"text":"- [ ] Same"}',
    "> 1. [X] Same\r\n>    - [ ] Same\r\n>    - [x] Same",
    "[ ] Same\r[ ] Same\n• [x] Same",
    "- [ ] Same\n\n  continuation\n\n- [ ] Same",
  ].join("\r\n\r\n");
  const markers = [...mapped(text).markers.values()];
  assert.equal(markers.length, 8);
  assert.equal(markers.map((at) => text[at]).join(""), "X x  x  ");
  assert.equal(markers[0], text.indexOf("[X]") + 1);
  const at = markers[4];
  const changed = replaceSpan(text, { start: at, end: at + 1 }, "x");
  assert.equal(changed, text.replace("\r[ ] Same\n", "\r[x] Same\n"));
  assert.deepEqual([...mapped(changed).markers.values()], markers);
});

test("moving an item preserves ordered slots, nested blocks, blank lines and unrelated content", () => {
  const text =
    "Before\n\n3. [ ] First\r\n   - child A\r\n   - child B\r\n\r\n4. [x] Second\n5. Last\n\nAfter";
  const [nested, parents] = mapped(text).lists.values();
  const result = moveItem(text, parents, 0, 2);
  assert.equal(
    result,
    "Before\n\n3. [x] Second\r\n\r\n4. Last\n5. [ ] First\r\n   - child A\r\n   - child B\n\nAfter",
  );
  assert.equal(
    moveItem(text, nested, 1, 0),
    text.replace("child A\r\n   - child B", "child B\r\n   - child A"),
  );
  assert.equal(moveItem(text, parents, 0, -1), text);
  assert.equal(moveItem(text, parents, 5, 1), text);
});

test("quoted and pasted lists preserve their original bullet styles", () => {
  const text = "> [ ] First\n> • [X] Other\n> ◦ Third\n\n[ ] First\n[ ] Second";
  const [quoted, bare] = mapped(text).lists.values();
  assert.equal(
    moveItem(text, quoted, 2, 0),
    "> ◦ Third\n> [ ] First\n> • [X] Other\n\n[ ] First\n[ ] Second",
  );
  assert.equal(
    moveItem(text, bare, 1, 0),
    "> [ ] First\n> • [X] Other\n> ◦ Third\n\n[ ] Second\n[ ] First",
  );
});

test("field values preserve the original delimiter, padding, Markdown and surrounding quotes", () => {
  const text =
    "> Owner:   **Ada**  \r\n>   Date = 2026-05-23\r\n> Owner:   **Ada**\r\n\r\nEnd";
  const { fields, values } = mapped(text);
  const [rows] = fields.values();
  const spans = rows.map((row) => values.get(row)!);
  assert.deepEqual(
    spans.map(({ start, end }) => text.slice(start, end)),
    ["**Ada**", "2026-05-23", "**Ada**"],
  );
  assert.equal(
    replaceSpan(text, spans[2], "Ana"),
    text.replace("**Ada**\r\n\r\nEnd", "Ana\r\n\r\nEnd"),
  );
  assert.deepEqual(values.get(rows[1].tokens[0]), spans[1]);
});

test("only ordinary prose exposes editable dates in a mixed Markdown document", () => {
  const text = [
    "## **2026-03-05**",
    "[2026-03-05](https://example.org/2026-03-05)",
    "~~~\n2026-03-05\n~~~",
    '{"date":"2026-03-05"}',
    "- [ ] 2026-03-05",
  ].join("\n\n");
  const ranges = [...mapped(text).values.values()].filter(
    ({ start, end }: Span) => text.slice(start, end) === "2026-03-05",
  );
  assert.deepEqual(
    ranges.map((range) => range.start),
    [text.indexOf("2026-03-05"), text.lastIndexOf("2026-03-05")],
  );
});

test("JSON panel values remain read-only while a neighbouring field is editable", () => {
  const text = 'Data: {"n":1.200,"n":9007199254740993}\nOwner: Team';
  const { fields, values } = mapped(text);
  const [rows] = fields.values();
  assert.equal(values.has(rows[0]), false);
  assert.equal(
    replaceSpan(text, values.get(rows[1])!, "Alice"),
    text.replace("Team", "Alice"),
  );
});

test("ordered-list moves across digit widths preserve nested items and quote prefixes", () => {
  const text = "> 9. One\r\n>    - [ ] child\r\n> 10. Two\r\n>     - [x] other";
  const [rows] = mapped(text).lists.values();
  const moved = moveItem(text, rows, 0, 1);
  assert.equal(
    moved,
    "> 9. Two\r\n>    - [x] other\r\n> 10. One\r\n>     - [ ] child",
  );
  const restored = moveItem(moved, [...mapped(moved).lists.values()][0], 1, 0);
  assert.equal(restored, text);
});

test("empty siblings and noncanonical checkbox spacing keep child markers and dates addressable", () => {
  const text = "1.\n2. [x]    Parent\n   - [ ]\t2026-03-15\n3. [ ] Final";
  const { markers, values } = mapped(text);
  assert.equal(markers.size, 3);
  const date = [...values.values()].find(
    ({ start, end }) => text.slice(start, end) === "2026-03-15",
  );
  assert.ok(date);
  assert.equal(
    replaceSpan(text, date, "2026-08-22"),
    text.replace("2026-03-15", "2026-08-22"),
  );
});
