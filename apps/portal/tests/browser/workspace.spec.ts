import {
  TenantEdition,
  TenantUserRoleType,
} from "../../src/shared/constants/backend-enums";
import { expect, test } from "./fixture";

for (const hasMembership of [false, true]) {
  test(`create and select a workspace ${hasMembership ? "as a member" : "without memberships"}`, async ({
    page,
  }) => {
    const member = {
      id: "0e753696-912c-4391-b18a-392a34a4efed",
      name: "Existing",
      slug: "existing",
      isActive: true,
      edition: TenantEdition.Free,
      currentUserRole: TenantUserRoleType.Member,
    };
    const created = {
      ...member,
      id: "e81a44f0-d643-44fe-bedc-c03162b810b8",
      name: "New team",
      slug: "new-team",
      edition: TenantEdition.Starter,
      currentUserRole: TenantUserRoleType.Owner,
    };
    const memberships = hasMembership ? [member] : [];
    await page.route(
      (url) => url.pathname.startsWith("/api/"),
      async (route) => {
        const request = route.request();
        const tenant = request.headers()["x-tenant-id"];
        switch (new URL(request.url()).pathname) {
          case "/api/user/user-profile":
            return route.fulfill({ json: { language: "en-US" } });
          case "/api/tenant/tenants/get-all":
            expect(tenant).toBeUndefined();
            return route.fulfill({ json: memberships });
          case "/api/tenant/tenants/create":
            expect(tenant).toBeUndefined();
            expect(request.method()).toBe("POST");
            expect(request.postDataJSON()).toEqual({
              name: created.name,
              edition: created.edition,
            });
            memberships.push(created);
            return route.fulfill({ status: 201, json: created.id });
          case "/api/tenant/tenants/get-client-key":
            expect(tenant).toBe(created.id);
            return route.fulfill({ json: "new-team-key" });
          default:
            throw new Error("Unexpected request " + request.url());
        }
      },
    );
    await page.goto("/tests/browser/records.html?path=/app/settings/tenant");
    const create = page.getByRole("button", { name: "Create workspace" });
    const save = page.getByRole("button", { name: "Save workspace" });
    const name = page.locator('input[name="name"]');
    if (hasMembership) {
      await expect(save).toBeDisabled();
      await create.click();
      await expect(name).toHaveValue("");
      await page.getByRole("button", { name: "Cancel" }).click();
      await expect(name).toHaveValue(member.name);
      await create.click();
    }
    await name.fill("x".repeat(129));
    await create.click();
    await expect(page.getByText("Use up to 128 characters.")).toBeVisible();
    await name.fill(created.name);
    await create.click();
    await expect(page.getByText("new-team-key")).toBeVisible();
    await expect(save).toBeEnabled();
    await name.fill("Unsaved rename");
    await create.click();
    await expect(name).toHaveValue("");
    await name.fill("Another team");
    await page.getByRole("button", { name: "Cancel" }).click();
    await expect(name).toHaveValue("Unsaved rename");
    expect(
      await page.evaluate(() =>
        localStorage.getItem("querify.portal.currentTenantId:synthetic-reader"),
      ),
    ).toBe(created.id);
  });
}
