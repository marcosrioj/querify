# Reading descriptions and answers

The Portal renders stored strings on demand in the browser. Use the shared reader for task and event descriptions, question summaries, answer bodies, context notes, space summaries and source metadata. Keep titles, small list excerpts, change comparisons and audit history as plain text. See the [user walkthrough](../../business/leitura-de-conteudo.md) and [MCP authoring guidance](../../integrations/mcp-server.md#writing-for-readers-in-the-portal).

## Reuse

Use the [shared components](../../../apps/portal/src/shared/ui/formatted-text/index.ts) under the Portal language provider. Pass the original string to the reader and the current draft to the preview. In a flex or grid layout, allow the containing column to shrink with `min-w-0`. Keep a reader outside labels, buttons, links and paragraph elements.

```tsx
import { FormattedText, TextPreview } from "@/shared/ui/formatted-text";

<FormattedText text={record.description ?? ""} />

<Textarea {...form.register("description")} />
<TextPreview text={form.watch("description") ?? ""} label="Description" />
```

`className` is optional on both components. Supply a translated field key as `label` to distinguish multiple preview disclosures. A closed preview does no parsing. An open preview uses the deferred draft for display. The form remains the only owner of its input and save action. Keep the existing tenant and account boundary around the parent screen. The reader has no data client, persistent cache, stored preferences or write callback.

## Recognition

| Input | Reading behavior |
|---|---|
| Short prose | Preserve whitespace and offer safe links without a toolbar. A blank line can separate different formats. |
| Markdown | `marked` provides GFM tokens with line breaks. React renders six heading levels, emphasis, strikeout, nested lists, disabled checkboxes, quotes, rules, inline and fenced code, links, references and aligned tables. Pasted bullets such as `•` and lines starting with `[x]` or `[ ]` also work. |
| Fields | Two or more consecutive lines with a letter-led name and a nonempty value, such as `Owner: Example` and `Priority=High`, form a definition list. Colons require a following space. |
| CSV, TSV and aligned text | Unlabelled data needs a plausible header, consistent widths and at least two body rows. Tabs, quotes, single-token cells or consistent numeric data help distinguish tables from prose. Fixed-width columns require matching offsets with at least two separating spaces. A `csv` or `tsv` fence permits one data row. Quoted fields can contain newlines and doubled quotes. Cells stay strings. |
| YAML and XML | Use a `yaml`, `yml` or `xml` fence for certainty. Document markers, indented YAML structures, XML declarations and matching tags can trigger a labelled code block. No YAML object creation, XML entity expansion, schema validation or syntax execution takes place. |
| JSON | A complete object or array, a JSON fence or multiple literals interleaved with prose can open independent panels. Inline code and apparent numeric citations stay inline. Invalid or ambiguous data remains available as text. |
| Recognizable values | Existing task, event, question and answer detail paths with a GUID link to the current Portal. Bare GUIDs, valid ISO calendar dates, 24-hour times and explicit currency amounts with two fractional digits receive subtle emphasis. No date, time zone, currency or numeric conversion occurs. |

### Lossless JSON

`json.ts` scans a bounded sequence of lexemes. It uses native JSON parsing only to validate syntax and compare decoded key names for table compatibility. Ordered key/value entries preserve repeated keys, escapes, numeric spelling, negative zero, exponents and arbitrarily precise integer digits. Pretty printing changes whitespace between tokens. Tree mode discloses nested groups and counts. Table mode requires a nonempty array of flat objects with matching unique keys and at most 20 columns. Column order follows the first record. Toggle back to the tree to inspect each record's order.

The original view and whole-text clipboard action use the exact prop. Block copy uses the block's contents without Markdown fences. Source matching restores indentation and line endings normalized by the lexer in recognized blocks. For ambiguous nested Markdown containers use the whole-text action for exact source, including quote and list prefixes. Clipboard denial offers a selected read-only field for manual copying. Browser controls and operating systems may normalize pasted line endings.

## Safety and limits

- Treat every string as untrusted, including existing data and content from MCP. The renderer uses a fixed set of React elements. HTML, images and unknown syntax stay inert. It never inserts markup, executes scripts, evaluates formulas, fetches previews, loads media or requests interpretation from an AI.
- `links.ts` validates both automatic and named links. HTTP(S) and `www.` links use a new tab with `noopener noreferrer`. Credentials, control characters, arbitrary schemes and arbitrary relative destinations are rejected. Email links accept a single address without headers. Telephone links require an international `+` prefix and 8–15 digits. Internal links only navigate to existing read routes. Normal access checks still apply.
- The mixed-document budget is 32,768 UTF-16 code units, 1,200 line breaks, 2,500 markup characters from the preflight set, 3,000 tokens, 20 levels of tokens and 24 data, table or code panels. Tables are limited to 20 columns and 1,000 cells per delimited or aligned table, with a shared 1,000-cell budget for GFM tables. The lexer can decline excessive nesting before constructing the tree.
- Standalone JSON accepts up to 262,144 UTF-16 code units, 32 container levels and 10,000 values. Root pages show 25 items. Groups over 128 values allow one child to open at a time and use five items per nested page.
- Above 4,000 code units or 65 lines, a keyboard-accessible scrolling region can expand in place. Oversized original text remains readable in pages of roughly 32,768 code units. Page boundaries keep surrogate pairs and CRLF together. Copy original always covers the entire input. A failed parse or exceeded budget falls back to text.
- No schema, API payload, storage, history, search, authorization or version changes are required. Existing save-time validation and normalization remain in their domain handlers.

See the [validation guide](../testing/validation-guide.md#formatted-content) for repeatable checks and synthetic screenshots.
