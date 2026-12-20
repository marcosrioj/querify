# Reading and editing descriptions and answers

The Portal renders stored strings on demand in the browser. Use the shared reader for task and event descriptions, question summaries, answer bodies, context notes, space summaries and source metadata. Keep titles, small list excerpts, change comparisons and audit history as plain text. See the [user walkthrough](../../business/leitura-de-conteudo.md) and [MCP authoring guidance](../../integrations/mcp-server.md#writing-for-readers-in-the-portal).

## Reuse

Use the [shared components](../../../apps/portal/src/shared/ui/formatted-text/index.ts) under the Portal language provider. Pass the original string to the reader and the current draft to the preview. In a flex or grid layout, allow the containing column to shrink with `min-w-0`. Keep a reader outside labels, buttons, links and paragraph elements.

```tsx
import { FormattedText, TextPreview } from "@/shared/ui/formatted-text";

<FormattedText text={record.description ?? ""} onSave={record.readOnly ? undefined : saveDescription} />

<Textarea {...form.register("description")} />
<TextPreview
  text={form.watch("description") ?? ""}
  label="Description"
  onChange={(value) => form.setValue("description", value, { shouldDirty: true, shouldValidate: true })}
/>
```

`className` is optional on both components. Supply a translated field key as `label` to distinguish multiple preview disclosures. A closed preview does no parsing. A preview with `onChange` uses the current draft, so each edit applies to the exact text in the textarea. The enclosing form owns the draft and the explicit save action. A display-only preview can defer rendering.

## Editing a record

The reader defaults to read-only. In record details the owning screen can provide an asynchronous `onSave` callback. A confirmed edit passes the new source to that callback. The screen uses the authenticated [text and description PATCH routes](../../backend/architecture/dotnet-backend-overview.md#portal-text-edits) and refreshes the data. It never submits a full record for an inline edit. Keep the tenant and account boundary around the parent screen and key each editor by record and field. Avoid attaching a callback to source metadata, audit entries, links or read-only records.

- Each field serializes changes while a request is pending. A failed write displays a localized error. A conflict triggers a refresh without replaying the stale change. Undo keeps up to 20 earlier source strings in memory per field and applies the previous value through the same callback. Unmounting or receiving an unrelated source invalidates this history.
- Checklist progress counts direct checkboxes per list. Toggling edits the mark inside the brackets. Move sibling items with the drag handle or up/down buttons. Subitems move with their parent. Recognized dates and labelled values can be edited in place. Changing a date or completing a checklist has no scheduling or lifecycle effect.
- A Markdown body cell can start with `[ ]`, `[x]`, `[X]`, `☐` or `☑`, optionally after a list marker. Separate any label from the box with whitespace. The label keeps inline formatting. Headers, inline code, escapes and links keep their Markdown meaning. If a reference definition would turn a tick into a link, the box is disabled. An unchecked marker counts as a checkbox in the parser budget.
- Click a box or press Space in an editable top-level Markdown table to change only the marker at the source row and column. Sorting and filtering stay active and the original row order is preserved. Table boxes are independent of list progress.
- The [source index](../../../apps/portal/src/shared/ui/formatted-text/document-edits.ts) maps lexer tokens to the original string. Preserve repeated labels, indentation and original line endings. Leave ambiguous spans read-only. Do not derive offsets from displayed text.
- Sort by a column heading, cycle back to source order or filter across columns. These operations are local, including for paged JSON. On writable top-level Markdown, CSV and TSV tables, clear the filter and choose **Save order** to write a reordered table. Double-click or use the pencil to edit a cell. Add a row or confirm its removal. The [table editor](../../../apps/portal/src/shared/ui/formatted-text/table-actions.ts) reparses the candidate and requires the expected cells and shape. The minimum data row count is two for inferred CSV/TSV and one for labelled CSV/TSV fences. Fixed-width and JSON tables support viewing, sorting and filtering only.

## Recognition

| Input | Reading behavior |
|---|---|
| Short prose | Preserve whitespace and offer safe links without a toolbar. A blank line can separate different formats. |
| Markdown | `marked` provides GFM tokens with line breaks. React renders six heading levels, emphasis, strikeout, nested lists, checkboxes, quotes, rules, inline and fenced code, links, references and aligned tables. Pasted bullets such as `•` and lines starting with `[x]` or `[ ]` also work. |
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
- The stored value remains a string. Reading, filtering, sorting for display and copying never write to the API. The owning module validates each explicit change and enforces access and concurrency. Keep all code and external instructions inert.

See the [validation guide](../testing/validation-guide.md#formatted-content) for repeatable checks and synthetic screenshots.
