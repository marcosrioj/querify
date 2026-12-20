import type { Page, Request } from "@playwright/test";
import {
  AnswerKind,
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
        originChannel: 1,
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
    if (path === "questions")
      await expect(page.getByRole("combobox", { name: "Status" })).toHaveText(
        "Active",
      );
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
    if (path === "questions")
      expect(write.postDataJSON().status).toBe(QuestionStatus.Active);
    if (path === "answers")
      expect(write.postDataJSON().kind).toBe(AnswerKind.Community);
  });
}
