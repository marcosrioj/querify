import type { Page } from "@playwright/test";
import { test, expect } from "./fixture";
import { review } from "../reader-example";

declare global {
  interface Window {
    synthetic: string;
    copies: string[];
  }
}

async function open(page: Page, value = review, params = "") {
  await page.addInitScript((text) => {
    window.synthetic = text;
    window.copies = [];
    Object.defineProperty(navigator, "clipboard", {
      configurable: true,
      value: {
        writeText: async (value: string) => {
          window.copies.push(value);
        },
      },
    });
  }, value);
  await page.goto("/tests/browser/reader.html" + params);
  await expect(page.locator(".qf-reader")).toBeVisible();
}

test("preserves source and copies fenced data, JSON, code and the entire original exactly", async ({
  page,
}) => {
  const code = "x = 1\r\ny = 2";
  const json = '{\r\n  "x": 12345678901234567890,\r\n  "x": 0.000\r\n}';
  const csv = "Name,Year\r\nA,2024\r\nB,2025";
  const original = [
    "# A & B 👋",
    "```python\r\n" + code + "\r\n```",
    "Details: " + json + " end",
    csv,
    "last  ",
  ].join("\r\n\r\n");
  await open(page, original);
  const toggle = page.getByRole("button", { name: "Show original" });
  await page.keyboard.press("Tab");
  await expect(toggle).toBeFocused();
  await page.keyboard.press("Enter");
  expect(await page.locator("pre").textContent()).toBe(original);
  await page.getByRole("button", { name: "Copy original" }).click();
  await page.getByRole("button", { name: "Show formatted" }).click();
  await page.getByRole("button", { name: "Copy code" }).click();
  await page.getByRole("button", { name: "Copy data" }).click();
  const panel = page.locator(".qf-json");
  await panel.getByRole("button", { name: "Copy original" }).click();
  await panel.getByRole("button", { name: "Copy formatted" }).click();
  expect(await page.evaluate(() => window.copies)).toEqual([
    original,
    code,
    csv,
    json,
    json.replaceAll("\r\n", "\n"),
  ]);
  await page.evaluate(() =>
    Object.defineProperty(navigator, "clipboard", { value: undefined }),
  );
  await page.getByRole("button", { name: "Copy code" }).click();
  const manual = page.getByRole("textbox", {
    name: "Copy the selected text manually.",
  });
  await expect(manual).toBeFocused();
  expect(
    await manual.evaluate((input: HTMLTextAreaElement) =>
      input.value.substring(input.selectionStart, input.selectionEnd),
    ),
  ).toBe(code.replaceAll("\r\n", "\n"));
});

test("exposes read-only checklists, headings, safe links, exact fields and native table headers", async ({
  page,
}, info) => {
  await open(page);
  await expect(
    page.getByRole("heading", { level: 1, name: "Project review" }),
  ).toBeVisible();
  await expect(page.getByRole("heading", { level: 2 })).toHaveCount(6);
  await expect(page.getByRole("checkbox")).toHaveCount(4);
  await expect(page.getByRole("checkbox", { checked: true })).toHaveCount(2);
  for (const box of await page.getByRole("checkbox").all())
    await expect(box).toBeDisabled();
  await expect(page.getByRole("term")).toHaveCount(5);
  await expect(page.getByRole("columnheader")).toHaveCount(3);
  await expect(
    page.getByRole("link", { name: "team@example.com" }),
  ).toHaveAttribute("href", "mailto:team@example.com");
  await expect(page.locator(".qf-json")).toContainText("120");
  await page
    .locator("article")
    .screenshot({ path: info.outputPath("review.png") });
});

test("localizes controls without translating stored text, expands the tree and pages through records", async ({
  page,
}, info) => {
  const rows = Array.from({ length: 28 }, (_, i) => ({
    name: "Status",
    id: i,
    ready: i % 2 === 0,
  }));
  await page.setViewportSize({ width: 375, height: 810 });
  await open(page, JSON.stringify(rows), "?dark&language=pt-BR");
  await expect(
    page.getByRole("button", { name: "Mostrar original" }),
  ).toBeVisible();
  const root = page.locator(".qf-json-toggle").first();
  await root.press("Space");
  await expect(root).toHaveAttribute("aria-expanded", "false");
  await root.press("Enter");
  await page.getByRole("button", { name: "Tabela", exact: true }).click();
  await expect(page.getByRole("row")).toHaveCount(26);
  await expect(page.getByRole("cell", { name: '"Status"' })).toHaveCount(25);
  await page.getByRole("button", { name: "Próxima página" }).click();
  await expect(page.getByRole("row")).toHaveCount(4);
  await page
    .locator("article")
    .screenshot({ path: info.outputPath("json-mobile.png") });
  await page.getByRole("button", { name: "Árvore" }).click();
  await expect(page.locator(".qf-json-body")).toContainText("27");
});

test("blocks resources, executable content, implicit actions and network side effects", async ({
  page,
  origin,
}) => {
  const requests: string[] = [];
  page.on("request", (req) => {
    if (
      !req.url().startsWith(origin) ||
      req.method() !== "GET" ||
      (["image", "media", "fetch", "xhr", "document"].includes(
        req.resourceType(),
      ) &&
        !req.url().includes("reader.html"))
    )
      requests.push(req.url());
  });
  const source = [
    "# Safe",
    '<script>window.copies.push("bad")</script>',
    '<iframe src="https://tracker.invalid/frame"></iframe>',
    '<img src="/pixel.gif">',
    "<style>body{background:url(https://tracker.invalid/pixel)}</style>",
    "![x](https://tracker.invalid/image)",
    "[blocked](javascript:alert(1))",
    "[no](data:text/html,abc)",
    "[unsafe](//tracker.invalid)",
    "[safe](https://example.org)",
    "`https://unlinked.test`",
    '{"html":"<img src=/bad>"}',
  ].join("\n\n");
  await open(page, source);
  await expect(
    page.locator(
      "article :is(script,img,iframe,video,audio,object,svg:not([aria-hidden]),style,link)",
    ),
  ).toHaveCount(0);
  await expect(page.getByRole("link")).toHaveCount(1);
  await expect(page.getByRole("link")).toHaveAttribute(
    "rel",
    "noopener noreferrer",
  );
  await page.getByRole("button", { name: "Show original" }).click();
  await page.getByRole("button", { name: "Show formatted" }).click();
  expect(await page.evaluate(() => window.copies)).toEqual([]);
  expect(requests).toEqual([]);
});

test("keeps long unparsed content available without constructing a large document tree", async ({
  page,
}) => {
  const source =
    "# plain\n" +
    "δ".repeat(32759) +
    "🚀" +
    "Ω".repeat(32766) +
    "\r\n" +
    "δ".repeat(255000);
  await open(page, source);
  const firstPage = page.locator(".reader-plain");
  expect(await firstPage.textContent()).toBe(source.slice(0, 32769));
  await page.getByRole("button", { name: "Next page" }).click();
  expect(await firstPage.textContent()).toBe(source.slice(32769, 65537));
  await page.getByRole("button", { name: "Previous page" }).click();
  expect(await firstPage.textContent()).toBe(source.slice(0, 32769));
  await expect(page.getByRole("heading")).toHaveCount(0);
  await expect(page.getByRole("region", { name: "Content" })).toBeVisible();
  await page.getByRole("button", { name: "Show more" }).click();
  await expect(page.getByRole("button", { name: "Show less" })).toHaveAttribute(
    "aria-expanded",
    "true",
  );
  await page.getByRole("button", { name: "Copy original" }).click();
  expect(await page.evaluate(() => window.copies[0])).toBe(source);
});

for (const dark of [false, true])
  test(
    "maintains local scrolling across screen widths in " +
      (dark ? "dark RTL" : "light LTR"),
    async ({ page }, info) => {
      const source = [
        review,
        "https://example.com/" + "a".repeat(1024),
        "Ω".repeat(1024),
        "```js\n" + "a".repeat(600) + "\n```",
        "| A | B | C | D | E | F |\n|---|---|---|---|---|---|\n| 1 | 2 | 3 | 4 | 5 | 6 |",
      ].join("\n\n");
      await open(page, source, dark ? "?dark&language=ar-SA" : "");
      for (const width of [320, 360, 375, 414, 768, 1024, 1279, 1280, 1440]) {
        await page.setViewportSize({ width, height: 860 });
        expect(
          await page.evaluate(() => document.documentElement.scrollWidth),
        ).toBeLessThanOrEqual(width);
        if (width === 320)
          expect(
            await page
              .locator(".reader-table")
              .last()
              .evaluate((el) => el.scrollWidth > el.clientWidth),
          ).toBe(true);
        if (width === 375 && dark)
          await page.screenshot({ path: info.outputPath("rtl.png") });
      }
    },
  );

test("bounds expansion of a large tree and preserves the complete JSON source", async ({
  page,
}) => {
  const data = JSON.stringify(
    Array.from({ length: 50 }, (_, i) => ({ details: [i, null, false] })),
  );
  await open(page, data);
  const toggles = page.locator(".qf-json-toggle");
  await expect(toggles).toHaveCount(26);
  await expect(
    page.locator('.qf-json-toggle[aria-expanded="true"]'),
  ).toHaveCount(1);
  const first = toggles.filter({ hasText: "[0]" }).first();
  await first.click();
  await expect(first).toHaveAttribute("aria-expanded", "true");
  await toggles.filter({ hasText: "[1]" }).first().click();
  await expect(first).toHaveAttribute("aria-expanded", "false");
  await page.getByRole("button", { name: "Next page" }).click();
  await page.getByRole("button", { name: "Copy original" }).click();
  expect(await page.evaluate(() => window.copies)).toEqual([data]);
});

test("JSON sort and filtering include later pages and leave the exact source intact", async ({
  page,
}) => {
  const data = JSON.stringify(
    Array.from({ length: 35 }, (_, i) => ({
      n: 35 - i,
      item: "Example " + (35 - i),
    })),
  );
  await open(page, data);
  await page.getByRole("button", { name: "Table", exact: true }).click();
  await page.getByRole("button", { name: "n", exact: true }).click();
  await expect(
    page.locator("tbody tr").first().locator("td").first(),
  ).toHaveText("1");
  await page.getByRole("searchbox", { name: "Filter rows" }).fill("Example 7");
  await expect(page.locator("tbody tr")).toHaveCount(1);
  await expect(page.locator("tbody")).toContainText("Example 7");
  await expect(page.getByRole("button", { name: "Edit cell" })).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Save order" })).toHaveCount(0);
  await page.getByRole("button", { name: "Show original" }).click();
  expect(await page.locator(".reader-original").textContent()).toBe(data);
});
