import assert from "node:assert/strict";
import { test } from "node:test";
import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { createServer } from "vite";
import { review } from "./reader-example";

test("shared reader renders inert React elements with portal localization", async (t) => {
  const vite = await createServer({
    envFile: false,
    server: { middlewareMode: true, watch: null, ws: false },
    optimizeDeps: { noDiscovery: true },
  });
  t.after(() => vite.close());
  const { FormattedText, TextPreview } = await vite.ssrLoadModule(
    "/src/shared/ui/formatted-text/index.ts",
  );
  const { PortalI18nContext } = await vite.ssrLoadModule(
    "/src/shared/lib/portal-i18n-context.ts",
  );
  function render(text: string, component = FormattedText) {
    return renderToStaticMarkup(
      createElement(
        PortalI18nContext.Provider,
        { value: { t: (s: string) => s, direction: "ltr" } },
        createElement(component, { text }),
      ),
    );
  }
  await t.test(
    "plain text and closed previews have no redundant controls",
    () => {
      const plain = render("short & multilingual 字 مرحبا 👋");
      assert.match(plain, /short &amp; multilingual 字 مرحبا 👋/);
      assert.doesNotMatch(plain, /<button/);
      const preview = render(review, TextPreview);
      assert.match(preview, /<summary>Preview/);
      assert.doesNotMatch(preview, /Project review/);
    },
  );
  await t.test(
    "supports all heading levels, nested lists, read-only checklists, quotes, code and GFM",
    () => {
      const html = render(
        [
          "# H1",
          "## H2",
          "### H3",
          "#### H4",
          "##### H5",
          "###### H6",
          "**Bold** *italic* ~~gone~~\nnext",
          "---",
          "> Outer\n> > Nested",
          "1. First\n   - Nested\n2. Next",
          "[x] Done\n[ ] Open",
          "• One\n• Two",
          "`https://example.org`",
          "```ts\nconst n = 1;\n```",
        ].join("\n\n"),
      );
      for (let n = 1; n <= 6; n++)
        assert.ok(html.includes("<h" + n + ">H" + n + "</h" + n + ">"));
      for (const part of [
        "<strong>Bold",
        "<em>italic",
        "<del>gone",
        "<br/>next",
        "<hr",
        "<ol",
        "<ul",
        ">One<",
        ">Nested<",
        "<code>https://example.org",
        ">ts</span>",
        "const n = 1;",
      ])
        assert.ok(html.includes(part), part);
      assert.equal(html.match(/<blockquote>/g)?.length, 2);
      assert.equal(html.match(/type="checkbox"/g)?.length, 2);
      assert.equal(html.match(/disabled=""/g)?.length, 2);
      assert.doesNotMatch(html, /href=/);
    },
  );
  await t.test(
    "renders only leading table markers as labelled boxes and retains inline formatting",
    () => {
      const html = render(
        [
          "| Item | Done | [x] |",
          "| --- | --- | --- |",
          "| Alpha | [ ] | - [X] **Ship** |",
          "| Beta | ☑ [Guide](https://example.org) | ☐ |",
          "| Gamma | [x](https://example.org) | `[ ]` |",
          "| Delta | \\[x] | Status [ ] |",
        ].join("\n"),
      );
      const boxes = html.match(/<input type="checkbox"[^>]*>/g) ?? [];
      assert.equal(boxes.length, 4);
      assert.ok(boxes.every((box) => box.includes('disabled=""')));
      assert.equal(boxes.filter((box) => box.includes('checked=""')).length, 2);
      assert.match(boxes[0], /aria-label="Incomplete · Done · Alpha"/);
      assert.match(html, /<strong>Ship<\/strong>/);
      assert.match(html, /<code>\[ \]<\/code>/);
      assert.equal(html.match(/href="https:\/\/example.org\/?"/g)?.length, 2);
    },
  );
  await t.test(
    "retains content around independent JSON panels and keeps invalid JSON readable",
    () => {
      const html = render(
        'Start {"x":1,"x":1.200} middle [true, false, null] end\n\n```json\n{"q": 3}\n```',
      );
      assert.equal(html.match(/class="qf-json"/g)?.length, 3);
      assert.match(
        html,
        /Start [\s\S]*1\.200[\s\S]*middle[\s\S]*null[\s\S]*end/,
      );
      assert.match(render('{"price": "**still raw**",}'), /\*\*still raw\*\*/);
      assert.match(render("**not closed"), /\*\*not closed/);
      assert.doesNotMatch(render('`{"n": 2}` and [5]'), /qf-json/);
    },
  );
  await t.test(
    "recognizes fields, references and aligned table headers",
    () => {
      const id = "11111111-2222-3333-4444-555555555555";
      const html = render(
        [
          "Owner: **Example**\nSite=www.example.org",
          "[link][ref] [Record](/app/questions/" + id + ")",
          "[ref]: https://example.test/docs",
          "|L|C|R|\n|:--|:--:|--:|\n|a|b|c|",
        ].join("\n\n"),
      );
      assert.match(html, /<dt>Owner<\/dt><dd><p><strong>Example/);
      assert.match(html, /href="https:\/\/www.example.org\/"/);
      assert.match(html, /href="https:\/\/example.test\/docs"/);
      assert.ok(html.includes('href="/app/questions/' + id + '"'));
      for (const align of ["left", "center", "right"])
        assert.ok(html.includes('scope="col" data-align="' + align + '"'));
    },
  );
  await t.test(
    "does not discard excess GFM cells or turn CSV values into formulas",
    () => {
      const malformed = render("a|b\n---|---\n1|2|keep");
      assert.match(malformed, /keep/);
      assert.doesNotMatch(malformed, /<table>/);
      assert.match(render("```csv\nName,Value\nx,=A1\n```"), /<td>=A1<\/td>/);
      assert.match(render("a\tb\nx\t2\ny\t3"), />TSV</);
    },
  );
  await t.test(
    "never emits HTML, images, script attributes or active links from inert data",
    () => {
      const html = render(
        [
          "---\nname: Demo\nparts:\n  - hello",
          '<?xml version="1.0"?>\n<item>https://test.invalid</item>',
          "![img](https://tracking.invalid/image)",
          "[JS](javascript:alert(1))",
          '<iframe src="https://tracking.invalid"></iframe>',
          '<svg onload="alert(1)"></svg>',
          "```html\n<img src=x>\n```",
        ].join("\n\n"),
      );
      assert.match(html, />YAML</);
      assert.match(html, />XML</);
      assert.match(html, /&lt;img src=x&gt;/);
      assert.doesNotMatch(html, /<(img|iframe|script)|<svg onload|href=/);
    },
  );
});
