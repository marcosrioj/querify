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
        acceptsQuestions: true,
        acceptsAnswers: true,
      };
    default:
      return { items: [], totalCount: 0 };
  }
}

async function interceptApi(page: Page) {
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
        return route.fulfill({ json: { language: "en-US", timeZone: "UTC" } });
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
