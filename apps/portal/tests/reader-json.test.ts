import assert from "node:assert/strict";
import test from "node:test";
import {
  formatJson,
  jsonPrefix,
  jsonTable,
  MAX_JSON_LENGTH,
  parseJson,
} from "../src/shared/ui/formatted-text/json";

function read(text: string) {
  const result = parseJson(text);
  assert.ok(result);
  return result;
}

test("JSON detection returns the unmodified prefix and excludes surrounding text", () => {
  const first =
    '{\r\n\t"message":"{\\"a\\":[]} }} \\\\", "details": [ {}, true ]}';
  const second = '[null, {"title": "日本語, [árvore]"}]';
  assert.equal(jsonPrefix(first + " and " + second), first);
  assert.equal(jsonPrefix(second + "."), second);
  assert.equal(jsonPrefix("Example: " + first), null);
  assert.equal(parseJson(first + " and " + second), null);
  assert.deepEqual(parseJson(" \t" + first + "\n"), read(first));
});

test("Pretty printing preserves exact keys, duplicate properties and numeric lexemes", () => {
  const raw =
    '{"9":9007199254740993123456789,"2":-0,"9":0.0000,"x":[1.20E+3000,{"":"\\u0041  \\/"}],"\\u0078":{}}';
  const expected = [
    "{",
    '  "9": 9007199254740993123456789,',
    '  "2": -0,',
    '  "9": 0.0000,',
    '  "x": [',
    "    1.20E+3000,",
    "    {",
    '      "": "\\u0041  \\/"',
    "    }",
    "  ],",
    '  "\\u0078": {}',
    "}",
  ].join("\n");
  const group = read(raw);
  assert.equal(group.children.length, 5);
  assert.equal(group.valueCount, 9);
  assert.equal(formatJson(group), expected);
  assert.deepEqual(read(expected), group);
});

test("JSON scalar highlighting keeps markup, URLs, and scripts as inert strings", () => {
  const input =
    '["<script>1</script>","https://example.test", -2, false, null]';
  assert.deepEqual(
    read(input).children.map(({ value }) => value),
    [
      { kind: "string", raw: '"<script>1</script>"' },
      { kind: "string", raw: '"https://example.test"' },
      { kind: "number", raw: "-2" },
      { kind: "boolean", raw: "false" },
      { kind: "null", raw: "null" },
    ],
  );
});

test("Only well-formed JSON objects or arrays qualify for the reader", () => {
  for (const raw of [
    "",
    "null",
    "2.3",
    "true",
    '"string"',
    "[x]",
    "[1,]",
    "{foo:2}",
    '{"a":1',
    '{"a": [2}',
    '["bad\\escape"]',
    '["bad\nstring"]',
    "[.2]",
    "[NaN]",
    "[01]",
    "[1 + 2]",
    '{"a":alert(1)}',
    "[/* comment */ 1]",
    '{"a": 1 "b":2}',
    "[\u00a01]",
  ]) {
    assert.equal(jsonPrefix(raw), null, raw);
    assert.equal(parseJson(raw), null, raw);
  }
  assert.equal(formatJson(read("[]")), "[]");
  assert.equal(formatJson(read("{}")), "{}");
});

test("Table columns follow the first record and preserve raw values across reordered records", () => {
  const raw =
    '[{"__proto__": 1.00, "x": "one"}, {"\\u0078":null, "__proto__":-0}]';
  const records = read(raw);
  const table = jsonTable(records);
  assert.deepEqual(table?.headers, ['"__proto__"', '"x"']);
  assert.deepEqual(
    table?.rows.map((row) => row.map((cell) => cell.raw)),
    [
      ["1.00", '"one"'],
      ["-0", "null"],
    ],
  );
  assert.deepEqual(records, read(raw));
});

test("Ambiguous, wide or nested records stay in tree view", () => {
  for (const raw of [
    "{}",
    "[]",
    "[{}]",
    "[1]",
    '[{"x": 1}, 2]',
    '[{"a":true},{"b":false}]',
    '[{"a":1,"a":2}]',
    '[{"a":1,"b":2},{"a":3,"\\u0061":4}]',
    '[{"a":1},{"a":1,"b":2}]',
    '[{"a":[]}]',
    '[{"a":{}}]',
    JSON.stringify([
      Object.fromEntries(Array.from({ length: 21 }, (_, i) => [i, i])),
    ]),
  ]) {
    assert.equal(jsonTable(read(raw)), null, raw);
  }
});

test("Bound JSON input, nesting and values without partially rendering oversized data", () => {
  const nested = (n: number) => "[".repeat(n) + "]".repeat(n);
  const items = (n: number) => JSON.stringify(Array(n).fill(1));
  const large = '["' + "a".repeat(MAX_JSON_LENGTH - 4) + '"]';
  assert.equal(jsonPrefix(large + " end"), large);
  assert.equal(jsonPrefix(nested(32)), nested(32));
  assert.equal(read(items(9999)).children.length, 9999);
  for (const text of [
    "[" + large + "]",
    nested(33),
    nested(100_000),
    items(10_000),
  ]) {
    assert.equal(jsonPrefix(text), null);
    assert.equal(parseJson(text), null);
  }
});
