import type { Page, Request } from "@playwright/test";
import {
  AnswerKind,
  AnswerStatus,
  VisibilityScope,
  QuestionStatus,
} from "../../src/shared/constants/backend-enums";
import { review } from "../reader-example";
import { expect, test } from "./fixture";

const id = "10157743-d52e-4a6a-a7b3-fbbc06989041";
const tenants = [
  "220d4d33-2339-4e35-8d87-f45904423059",
  "ee15ca32-7ca2-4a3f-b743-76f4c506a83a",
];
const original = review + '\n\n{"total":9007199254740993,"total":2.00}\n';
const edited =
  '  ## Revisão técnica\n\n{"id":9007199254740993,"id":1.00}\n\n- [ ] 確認  \n';

// The two workspaces deliberately have different content under the same ID.
function record(path: string, tenantId: string) {
  const content =
    tenantId === tenants[0] ? "# Private to the first team" : original;
  const entry = {
    id,
    title: "Technical review",
    etag: "1",
    completed: false,
    description: content,
  };
  const qna = {
    id,
    tenantId,
    status: 6,
    visibility: 1,
    sort: 1,
    aiConfidenceScore: 0,
    sources: [],
  };
  switch (path) {
    case `/api/planning/tasks/${id}`:
      return { ...entry, listId: "inbox", dueDate: null, deadline: null };
    case `/api/planning/events/${id}`:
      return {
        ...entry,
        dueDate: "2026-04-20",
        endDate: "2026-04-21",
        zone: "UTC",
        reminderMode: "default",
        reminders: [],
        visibility: "default",
        transparency: "opaque",
      };
    case "/api/planning/tasks":
      return {
        tasks: [],
        lists: [{ id: "inbox", title: "Inbox" }],
        totalCount: 0,
      };
    case `/api/qna/question/${id}`:
      return {
        ...qna,
        status: QuestionStatus.Active,
        title: "How do we prepare?",
        spaceId: id,
        spaceSlug: "support",
        originChannel: 26,
        visibility:
          tenantId === tenants[0]
            ? VisibilityScope.Internal
            : VisibilityScope.Public,
        tags: [],
        answers: [],
        activity: [],
        feedbackScore: 0,
        summary: "Use the **review guide**.",
        contextNote: content,
      };
    case `/api/qna/answer/${id}`:
      return {
        ...qna,
        headline: "Use the review guide",
        kind: AnswerKind.Community,
        questionId: id,
        followUpQuestions: [],
        score: 0,
        voteScore: 0,
        body: content,
        contextNote: "For **technical teams**.",
      };
    case `/api/qna/space/${id}`:
      return {
        ...qna,
        name: "Support",
        slug: "support",
        tags: [],
        curatedSources: [],
        language: "en-US",
        questionCount: 0,
        acceptsQuestions: true,
        acceptsAnswers: true,
      };
    default:
      return { items: [], totalCount: 0 };
  }
}

async function interceptApi(page: Page, language = "en-US") {
  const writes: Request[] = [];
  await page.route(
    (url) => url.pathname.startsWith("/api/"),
    async (route) => {
      const request = route.request();
      const path = new URL(request.url()).pathname;
      if (request.method() !== "GET") {
        writes.push(request);
        return route.fulfill({ json: id });
      }
      if (path === "/api/user/user-profile") {
        return route.fulfill({ json: { language, timeZone: "UTC" } });
      }
      if (path === "/api/tenant/tenants/get-all") {
        return route.fulfill({
          json: tenants.map((id, i) => ({
            id,
            name: `Team ${i}`,
            slug: `team-${i}`,
            isActive: true,
            edition: 1,
            currentUserRole: 1,
          })),
        });
      }
      const tenantId = request.headers()["x-tenant-id"];
      expect(tenants).toContain(tenantId);
      return route.fulfill({ json: record(path, tenantId) });
    },
  );
  return writes;
}

for (const [path, endpoint, field] of [
  ["planning/tasks", "planning/tasks", "description"],
  ["planning/events", "planning/events", "description"],
  ["questions", "qna/question", "contextNote"],
  ["answers", "qna/answer", "body"],
] as const) {
  test(`${path} isolates workspaces and preserves text through preview and explicit save`, async ({
    page,
  }, testInfo) => {
    const writes = await interceptApi(page);
    const mobile = path === "planning/events" || path === "answers";
    if (mobile) {
      await page.setViewportSize({ width: 390, height: 844 });
      await page.emulateMedia({ colorScheme: "dark" });
    }
    await page.goto(`/tests/browser/records.html?path=/app/${path}/${id}`);
    const privateText = page.getByRole("heading", {
      name: "Private to the first team",
    });
    await expect(privateText).toBeVisible();
    await page.getByRole("button", { name: "Switch workspace" }).click();
    const heading = page.getByRole("heading", { name: "Project review" });
    await expect(heading).toBeVisible();
    await expect(page.getByText(/Private to the first team/)).toHaveCount(0);
    if (path === "questions")
      await expect(
        page.locator("strong").filter({ hasText: "review guide" }),
      ).toBeVisible();
    if (path === "answers")
      await expect(
        page.locator("strong").filter({ hasText: "technical teams" }),
      ).toBeVisible();
    const card = page.locator('[data-slot="card"]').filter({ has: heading });
    await expect(card).toBeVisible();
    expect(
      await card.evaluate((node) => node.scrollWidth <= node.clientWidth + 1),
    ).toBe(true);
    await card.screenshot({ path: testInfo.outputPath("details.png") });
    await card
      .locator(".qf-reader")
      .filter({ has: heading })
      .getByRole("button", { name: "Show original", exact: true })
      .click();
    const raw = page.locator('pre[aria-label="Original text"]:visible');
    await expect(raw).toBeVisible();
    expect(await raw.textContent()).toBe(original);

    await page
      .getByRole("link", { name: /^Edit\b/ })
      .first()
      .click();
    const textarea = page.locator(`textarea[name="${field}"]`);
    await expect(textarea).toHaveValue(original);
    if (path === "questions") {
      await expect(page.getByRole("combobox", { name: "Status" })).toHaveText(
        "Active",
      );
      const channel = page.getByRole("combobox", { name: "Origin channel" });
      await expect(channel).toHaveText("Other");
      await expect(channel).toBeDisabled();
    }
    if (path === "answers")
      await expect(
        page.getByRole("combobox", { name: "Answer kind" }),
      ).toHaveText("Community");
    const preview =
      field === "description"
        ? page.getByText("Preview", { exact: true })
        : page.getByLabel(
            field === "body" ? "Preview · Body" : "Preview · Context note",
          );
    await preview.press("Enter");
    await expect(heading).toBeVisible();
    const draft = page.locator(".qf-preview[open]");
    await draft.getByRole("checkbox").first().uncheck();
    await expect(textarea).toHaveValue(original.replace("[x]", "[ ]"));
    await draft.getByRole("button", { name: "Undo" }).click();
    await expect(textarea).toHaveValue(original);
    await draft.getByRole("searchbox", { name: "Filter rows" }).press("Enter");
    expect(writes).toHaveLength(0);
    await textarea.fill(edited);
    await expect(
      page.getByRole("heading", { name: "Revisão técnica" }),
    ).toBeVisible();
    await page
      .getByRole("button", { name: "Show original", exact: true })
      .click();
    await expect(raw).toBeVisible();
    expect(await raw.textContent()).toBe(edited);
    await expect(textarea).toHaveValue(edited);
    expect(writes).toHaveLength(0);

    await page.getByRole("button", { name: /^Save( changes)?$/ }).click();
    await expect.poll(() => writes.length).toBe(1);
    const [write] = writes;
    expect(write.method()).toBe("PUT");
    expect(new URL(write.url()).pathname).toBe(`/api/${endpoint}/${id}`);
    expect(write.headers()["x-tenant-id"]).toBe(tenants[1]);
    expect(write.postDataJSON()[field]).toBe(edited);
    if (path === "questions") {
      expect(write.postDataJSON().status).toBe(QuestionStatus.Active);
      expect(write.postDataJSON().originChannel).toBe(26);
    }
    if (path === "answers")
      expect(write.postDataJSON().kind).toBe(AnswerKind.Community);
  });
}

test("accepted answers must be active and public when the question is public", async ({
  page,
}) => {
  await interceptApi(page);
  const filters: (string | null)[] = [];
  page.on("request", (request) => {
    const { pathname, searchParams } = new URL(request.url());
    if (
      pathname === "/api/qna/answer" &&
      searchParams.get("QuestionId") === id &&
      searchParams.get("Status") === String(AnswerStatus.Active)
    ) {
      filters.push(searchParams.get("Visibility"));
    }
  });
  await page.goto(`/tests/browser/records.html?path=/app/questions/${id}`);
  await expect.poll(() => filters).toEqual([null]);
  await page.getByRole("button", { name: "Switch workspace" }).click();
  await expect
    .poll(() => filters)
    .toEqual([null, String(VisibilityScope.Public)]);
});

test("archiving the selected answer clears the unsaved choice", async ({
  page,
}) => {
  const writes = await interceptApi(page);
  const answer = record(`/api/qna/answer/${id}`, tenants[0]);
  const alternative = {
    ...answer,
    id: tenants[1],
    headline: "Alternative response",
  };
  await page.route(
    (url) => url.pathname === "/api/qna/answer",
    (route) => {
      const items = writes.length ? [alternative] : [answer, alternative];
      return route.fulfill({ json: { items, totalCount: items.length } });
    },
  );
  await page.goto(`/tests/browser/records.html?path=/app/questions/${id}`);
  const picker = page.locator("#question-accepted-answer-picker");
  const confirm = page.getByRole("button", { name: "Set accepted answer" });
  await picker.click();
  await page.getByRole("option", { name: /Use the review guide/ }).click();
  await expect(confirm).toBeEnabled();
  await page
    .locator("#question-answers-section")
    .getByRole("button", { name: "Archive" })
    .first()
    .click();
  await expect(picker).toContainText("Select accepted answer");
  await expect(confirm).toBeDisabled();
  expect(writes).toHaveLength(1);
  expect(writes[0].postDataJSON().status).toBe(AnswerStatus.Archived);
});

test("dashboard uses every question as the denominator for reusable coverage", async ({
  page,
}) => {
  await interceptApi(page);
  await page.route(
    (url) => url.pathname === "/api/qna/question",
    (route) => {
      const status = new URL(route.request().url()).searchParams.get("Status");
      const totalCount =
        status === null ? 4 : status === String(QuestionStatus.Active) ? 1 : 3;
      return route.fulfill({ json: { items: [], totalCount } });
    },
  );
  await page.goto("/tests/browser/records.html?path=/app/dashboard");
  await expect(
    page.getByRole("progressbar", { name: "Reusable questions" }),
  ).toHaveAttribute("aria-valuenow", "25");
});

test("space setup accepts an automatically generated slug or a one-character slug", async ({
  page,
}) => {
  await interceptApi(page);
  await page.goto("/tests/browser/records.html?path=/app/spaces/new");
  const name = page.locator('input[name="name"]');
  const slug = page.locator('input[name="slug"]');
  const step = page.getByText("Name and slug", { exact: true }).first();
  await expect(step).toBeVisible();
  await name.fill("Information");
  await slug.fill("a");
  await expect(step).toBeHidden();
  await slug.clear();
  await expect(slug).toHaveValue("");
  await expect(step).toBeHidden();
});

// The fixture accepts only a narrow update against the current source.
// A successful write changes the subsequent GET, as it does in the Portal.
const inlineRecords = [
  ["planning/tasks", "planning/tasks", "description"],
  ["planning/events", "planning/events", "description"],
  ["questions", "qna/question", "contextNote"],
  ["questions", "qna/question", "summary"],
  ["answers", "qna/answer", "body"],
  ["answers", "qna/answer", "contextNote"],
  ["spaces", "qna/space", "summary"],
] as const;
const listText =
  "## Review\r\n\r\n- [ ] Test\r\n- [x] Test\r\n\r\n```md\r\n- [ ] Test\r\n```\r\n";

async function openEditable(
  page: Page,
  [path, endpoint, field]: (typeof inlineRecords)[number],
  initial = listText,
  options: { readOnly?: boolean; language?: string; conflict?: boolean } = {},
) {
  const writes = await interceptApi(page, options.language);
  const url = `/api/${endpoint}/${id}`;
  const planning = field === "description";
  const patch = url + (planning ? "/description" : "/text");
  let revision = 1;
  let text = initial;
  await page.route(
    (target) => target.pathname === url || target.pathname === patch,
    async (route) => {
      const request = route.request();
      const tenant = request.headers()["x-tenant-id"];
      if (tenant !== tenants[0]) return route.fallback();
      if (request.method() === "GET") {
        return route.fulfill({
          json: {
            ...record(url, tenant),
            [field]: text,
            ...(planning
              ? { etag: String(revision), readOnly: options.readOnly }
              : {}),
          },
        });
      }
      writes.push(request);
      expect(request.method()).toBe("PATCH");
      expect(new URL(request.url()).pathname).toBe(patch);
      const body = request.postDataJSON();
      const next: string = planning ? body.description : body.text;
      expect(body).toEqual(
        planning
          ? { etag: String(revision), description: next }
          : { field, original: text, text: next },
      );
      revision++;
      if (options.conflict && revision === 2) {
        text = initial.replace("## Review", "## Newer version");
        return route.fulfill({
          status: 409,
          json: { MessageError: "This record changed. Refresh and try again." },
        });
      }
      text = next;
      return route.fulfill({ json: id });
    },
  );
  await page.goto(`/tests/browser/records.html?path=/app/${path}/${id}`);
  const reader = page.locator(".qf-reader").filter({
    has: page.getByRole("heading", { name: "Review", exact: true }),
  });
  await expect(reader).toBeVisible();
  return { reader, writes, text: () => text };
}

for (const target of inlineRecords) {
  test(`${target[0]} edits only ${target[2]} and undoes with the new version`, async ({
    page,
  }) => {
    const { reader, writes, text } = await openEditable(page, target);
    const progress = reader.getByRole("progressbar", {
      name: "Checklist progress",
    });
    await expect(progress).toHaveAttribute("value", "1");
    await expect(reader.getByRole("checkbox")).toHaveCount(2);
    await reader.getByRole("checkbox").first().press("Space");
    await expect(progress).toHaveAttribute("value", "2");
    expect(text()).toBe(listText.replace("[ ]", "[x]"));
    expect(writes).toHaveLength(1);
    await reader.getByRole("button", { name: "Undo" }).click();
    await expect(progress).toHaveAttribute("value", "1");
    expect(text()).toBe(listText);
    expect(writes).toHaveLength(2);
    expect(writes[1].headers()["x-tenant-id"]).toBe(tenants[0]);
    await expect(reader.getByRole("button", { name: "Undo" })).toHaveCount(0);
  });
}

test("read-only records expose progress without editing controls", async ({
  page,
}) => {
  const { reader, writes } = await openEditable(
    page,
    inlineRecords[1],
    listText,
    { readOnly: true },
  );
  await expect(reader.getByRole("checkbox").first()).toBeDisabled();
  await expect(reader.getByRole("button", { name: "Move up" })).toHaveCount(0);
  await expect(reader.getByRole("progressbar")).toHaveAttribute("max", "2");
  expect(writes).toHaveLength(0);
});

test("a conflicting edit reloads the current version without replay or undo", async ({
  page,
}) => {
  const { reader, writes } = await openEditable(
    page,
    inlineRecords[2],
    listText,
    { conflict: true },
  );
  await reader.getByRole("checkbox").first().click();
  await expect(
    page.getByRole("heading", { name: "Newer version" }),
  ).toBeVisible();
  await expect(page.locator(".qf-reader").getByRole("alert")).toContainText(
    "conflicts",
  );
  await expect(page.getByRole("checkbox").first()).not.toBeChecked();
  await expect(page.getByRole("button", { name: "Undo" })).toHaveCount(0);
  expect(writes).toHaveLength(1);
});

test("reorders a list and edits field and date values without updating the schedule", async ({
  page,
}) => {
  const source =
    listText +
    "\r\nOwner: Team\r\nPriority=High\r\n\r\nReady by 2026-04-19.\r\n";
  const { reader, writes, text } = await openEditable(
    page,
    inlineRecords[1],
    source,
  );
  await reader.getByRole("button", { name: "Move down" }).first().click();
  await expect(reader.getByRole("checkbox").first()).toBeChecked();
  const moved = source.replace(
    "- [ ] Test\r\n- [x] Test",
    "- [x] Test\r\n- [ ] Test",
  );
  expect(text()).toBe(moved);
  await reader.getByRole("button", { name: /Edit field.*Owner/ }).click();
  const owner = reader.getByRole("textbox", { name: /Owner/ });
  await owner.fill("Another team");
  await owner.press("Enter");
  await expect(reader).toContainText("Another team");
  const date = reader.getByRole("button", { name: /Edit date.*2026-04-19/ });
  await date.click();
  await reader.locator('input[type="date"]').fill("2026-04-22");
  await reader.getByRole("button", { name: "Save", exact: true }).click();
  await expect(
    reader.getByRole("button", { name: /Edit date.*2026-04-22/ }),
  ).toBeVisible();
  expect(text()).toBe(
    moved.replace("Team", "Another team").replace("04-19", "04-22"),
  );
  expect(writes).toHaveLength(3);
  await page.getByRole("button", { name: "Switch workspace" }).click();
  await expect(
    page.getByRole("heading", { name: "Project review" }),
  ).toBeVisible();
  await expect(page.getByRole("button", { name: "Undo" })).toHaveCount(0);
});

const tableChecklist = [
  "## Review",
  "",
  "| Item | Done |",
  "| :--- | :---: |",
  "| Other   |   - [ ] **Ship**   |",
  "| Batch Z |  [X]  |",
  "| Batch A |   - [ ] **Ship**   |",
  "",
  "After",
  "",
].join("\r\n");

test("table checkbox clicks and Space edit the source row without changing its sort or filter", async ({
  page,
}) => {
  const { reader, writes, text } = await openEditable(
    page,
    inlineRecords[2],
    tableChecklist,
  );
  const rows = reader.locator("tbody tr");
  const filter = reader.getByRole("searchbox", { name: "Filter rows" });
  await reader.getByRole("button", { name: "Item", exact: true }).click();
  await filter.fill("batch");
  await expect(rows).toHaveCount(2);
  await expect(rows.first()).toContainText("Batch A");
  await expect(rows.first().locator("strong")).toHaveText("Ship");
  const first = rows.first().getByRole("checkbox");
  const last = rows.last().getByRole("checkbox");
  await expect(first).not.toBeChecked();
  await expect(last).toBeChecked();
  expect(writes).toHaveLength(0);

  await first.click();
  const checked = tableChecklist.replace(
    "Batch A |   - [ ]",
    "Batch A |   - [x]",
  );
  await expect.poll(text).toBe(checked);
  await expect(first).toBeChecked();
  await expect(filter).toHaveValue("batch");
  await expect(rows.first()).toContainText("Batch A");
  await expect(last).toBeEnabled();
  await last.press("Space");
  await expect.poll(text).toBe(checked.replace("[X]", "[ ]"));
  await expect(last).not.toBeChecked();
  await expect(filter).toHaveValue("batch");
  await expect(rows).toHaveCount(2);
  await expect(rows.last()).toContainText("Batch Z");
  expect(writes).toHaveLength(2);

  const undo = reader.getByRole("button", { name: "Undo" });
  await undo.click();
  await expect(last).toBeChecked();
  expect(text()).toBe(checked);
  await undo.click();
  await expect(undo).toHaveCount(0);
  expect(text()).toBe(tableChecklist);
  expect(writes).toHaveLength(4);
});

test("a Markdown reference named x prevents a tick from creating a link", async ({
  page,
}) => {
  const { reader, writes } = await openEditable(
    page,
    inlineRecords[0],
    "## Review\n\n| Done | Item |\n| --- | --- |\n| [ ] | Review |\n| [X] | Link |\n\n[x]: https://example.org",
  );
  const table = reader.getByRole("table");
  await expect(
    table.getByRole("checkbox", { name: /Done · Review/ }),
  ).toBeDisabled();
  await expect(table.getByRole("link", { name: "X" })).toBeVisible();
  expect(writes).toHaveLength(0);
});

test("read-only events show disabled Markdown table checkboxes", async ({
  page,
}) => {
  const { reader, writes } = await openEditable(
    page,
    inlineRecords[1],
    tableChecklist,
    { readOnly: true },
  );
  const boxes = reader.getByRole("table").getByRole("checkbox");
  await expect(boxes).toHaveCount(3);
  await expect(boxes.nth(1)).toBeChecked();
  for (const box of await boxes.all()) await expect(box).toBeDisabled();
  expect(writes).toHaveLength(0);
});

test("a table checkbox in a task preview updates only the draft and supports undo", async ({
  page,
}) => {
  const draft = tableChecklist.replaceAll("\r\n", "\n");
  const { writes, text } = await openEditable(page, inlineRecords[0], draft);
  await page
    .getByRole("link", { name: /^Edit\b/ })
    .first()
    .click();
  const textarea = page.locator('textarea[name="description"]');
  await expect(textarea).toHaveValue(draft);
  await page.getByText("Preview", { exact: true }).click();
  const preview = page.locator(".qf-preview[open]");
  await preview.getByRole("table").getByRole("checkbox").nth(1).press("Space");
  await expect(textarea).toHaveValue(draft.replace("[X]", "[ ]"));
  await preview.getByRole("button", { name: "Undo" }).click();
  await expect(textarea).toHaveValue(draft);
  expect(text()).toBe(draft);
  expect(writes).toHaveLength(0);
});

const tableText =
  "## Review\n\n| Name | Qty |\n| :--- | ---: |\n| Tea | 20 |\n| Cake | 3 |\n\nAfter\n";
test("sorting and filtering stay local until an explicit order save, then cells and rows use source positions", async ({
  page,
}) => {
  const { reader, writes, text } = await openEditable(
    page,
    inlineRecords[0],
    tableText,
  );
  const filter = reader.getByRole("searchbox", { name: "Filter rows" });
  await reader.getByRole("button", { name: "Qty", exact: true }).click();
  await expect(reader.locator("tbody tr").first()).toContainText("Cake");
  await filter.fill("tea");
  await expect(reader.locator("tbody tr")).toHaveCount(1);
  await expect(reader.getByRole("button", { name: "Save order" })).toHaveCount(
    0,
  );
  await filter.clear();
  expect(writes).toHaveLength(0);
  await reader.getByRole("button", { name: "Save order" }).click();
  const sorted = tableText.replace(
    "| Tea | 20 |\n| Cake | 3 |",
    "| Cake | 3 |\n| Tea | 20 |",
  );
  await expect.poll(text).toBe(sorted);
  await expect(reader.getByRole("button", { name: "Undo" })).toBeVisible();
  await reader.locator("td").filter({ hasText: "Tea" }).dblclick();
  const cell = page.getByRole("textbox", { name: "Edit cell" });
  await cell.fill("Tea | Iced");
  await cell.press("Enter");
  await expect(
    reader.locator("td").filter({ hasText: "Tea | Iced" }),
  ).toBeVisible();
  const changed = sorted.replace("Tea", "Tea \\| Iced");
  expect(text()).toBe(changed);
  await reader.getByRole("button", { name: "Add row" }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByRole("textbox", { name: "Name" }).fill("Soda");
  await dialog.getByRole("textbox", { name: "Qty" }).fill("4");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  const soda = reader.getByRole("row").filter({ hasText: "Soda" });
  await expect(soda).toBeVisible();
  await soda.getByRole("button", { name: "Delete row" }).click();
  await page
    .getByRole("alertdialog")
    .getByRole("button", { name: "Cancel" })
    .click();
  expect(writes).toHaveLength(3);
  await soda.getByRole("button", { name: "Delete row" }).click();
  await page
    .getByRole("alertdialog")
    .getByRole("button", { name: "Delete", exact: true })
    .click();
  await expect(soda).toHaveCount(0);
  expect(text()).toBe(changed);
  expect(writes).toHaveLength(4);
});

test("keeps the current source on failed requests and locks the field while saving", async ({
  page,
}) => {
  const { reader, writes, text } = await openEditable(page, inlineRecords[0]);
  const box = reader.getByRole("checkbox").first();
  let release!: () => void;
  const pending = new Promise<void>((resolve) => {
    release = resolve;
  });
  await page.route(
    "**/description",
    async (route) => {
      await pending;
      return route.fulfill({
        status: 403,
        json: { MessageError: "workspace unavailable" },
      });
    },
    { times: 1 },
  );
  await box.click();
  await expect(box).toBeDisabled();
  await expect(reader).toContainText("Saving…");
  release();
  await expect(reader.getByRole("alert")).toContainText(
    "You do not have access",
  );
  await expect(box).toBeEnabled();
  await expect(box).not.toBeChecked();
  expect(writes).toHaveLength(0);
  expect(text()).toBe(listText);
  await box.click();
  await expect(box).toBeChecked();
  await expect(reader.getByRole("alert")).toHaveCount(0);
  expect(writes).toHaveLength(1);
});

test("drag reorder and two consecutive edits can be undone in order", async ({
  page,
}) => {
  const { reader, text } = await openEditable(page, inlineRecords[0]);
  await reader
    .getByTitle("Drag to reorder")
    .first()
    .dragTo(reader.getByRole("listitem").last());
  const moved = listText.replace(
    "- [ ] Test\r\n- [x] Test",
    "- [x] Test\r\n- [ ] Test",
  );
  const first = reader.getByRole("checkbox").first();
  await expect(first).toBeChecked();
  expect(text()).toBe(moved);
  await first.click();
  await expect(first).not.toBeChecked();
  const undo = reader.getByRole("button", { name: "Undo" });
  await undo.click();
  await expect(first).toBeChecked();
  expect(text()).toBe(moved);
  await undo.click();
  await expect(undo).toHaveCount(0);
  expect(text()).toBe(listText);
});

for (const [language, undo, filter, width] of [
  ["pt-BR", "Desfazer", "Filtrar linhas", 375],
  ["ar-SA", "تراجع", "تصفية الصفوف", 320],
] as const) {
  test(`editable controls fit the mobile layout and use ${language}`, async ({
    page,
  }, info) => {
    await page.setViewportSize({ width, height: 800 });
    await page.emulateMedia({
      colorScheme: language === "ar-SA" ? "dark" : "light",
    });
    const source =
      listText + "\r\n" + tableChecklist.slice("## Review\r\n\r\n".length);
    const { reader, text } = await openEditable(
      page,
      inlineRecords[0],
      source,
      { language },
    );
    await reader.getByRole("checkbox").first().click();
    await expect(reader.getByRole("button", { name: undo })).toBeVisible();
    await expect(reader.getByRole("searchbox", { name: filter })).toBeVisible();
    const box = reader.getByRole("table").getByRole("checkbox").first();
    await box.click();
    await expect(box).toBeChecked();
    expect(
      await reader.evaluate((node) => node.scrollWidth <= node.clientWidth + 1),
    ).toBeTruthy();
    await reader.screenshot({ path: info.outputPath("editable.png") });
    await reader.getByRole("button", { name: undo }).click();
    await expect(box).not.toBeChecked();
    await reader.getByRole("button", { name: undo }).click();
    await expect.poll(text).toBe(source);
  });
}

test("date cells in a CSV fence keep the original quoting and line endings", async ({
  page,
}) => {
  const source =
    '## Review\r\n\r\n```csv\r\nName,Date\r\n"First, second",2026-04-01\r\n```\r\n';
  const { reader, text, writes } = await openEditable(
    page,
    inlineRecords[2],
    source,
  );
  const date = reader.locator("td").filter({ hasText: "2026-04-01" });
  await date.getByRole("button", { name: "Edit cell" }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByRole("button", { name: "Edit date" }).click();
  await dialog.locator('input[type="date"]').fill("2026-05-02");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(
    reader.locator("td").filter({ hasText: "2026-05-02" }),
  ).toBeVisible();
  expect(text()).toBe(source.replace("04-01", "05-02"));
  expect(writes).toHaveLength(1);
});

test("editing a question summary observes the form limit and cancel makes no request", async ({
  page,
}) => {
  const source = "## Review\n\nOwner: Portal\nPriority: High";
  const { reader, writes } = await openEditable(page, inlineRecords[3], source);
  const edit = reader.getByRole("button", { name: /Edit field.*Owner/ });
  await edit.click();
  const owner = reader.getByRole("textbox", { name: /Owner/ });
  await owner.fill("Discard");
  await owner.press("Escape");
  await expect(reader).toContainText("Portal");
  await edit.click();
  await owner.fill("a".repeat(500));
  await owner.press("Enter");
  await expect(reader.getByRole("alert")).toContainText(
    "Use up to 500 characters.",
  );
  expect(writes).toHaveLength(0);
});
