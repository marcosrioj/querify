import test from "node:test";
import assert from "node:assert/strict";
import { portalReturnPath } from "../src/platform/auth/return-path";
import {
  activeWorkspaces,
  selectedWorkspace,
} from "../src/platform/tenant/workspaces";
import {
  TenantEdition,
  TenantUserRoleType,
  SourceUploadStatus,
} from "../src/shared/constants/backend-enums";
import { isSourceUploadStatusPayload } from "../src/shared/realtime/portal-notification-types";
import {
  getNavigationGroups,
  portalModules,
} from "../src/shared/constants/navigation";

test("Login only returns to an internal Portal route", () => {
  const origin = "https://portal.example.org";
  const route = "/app/planning/tasks?page=2#next";
  assert.equal(portalReturnPath(route, origin), route);
  for (const invalid of [
    null,
    {},
    "https://example.org",
    "//evil.invalid/",
    "/login",
    "/app/../logout",
    "/app/%2e%2e/admin",
    "/app/\\outside",
  ]) {
    assert.equal(portalReturnPath(invalid, origin), "/app/dashboard");
  }
});

test("Workspace selection uses active memberships and their own roles", () => {
  const member = {
    id: "1",
    name: "Alpha",
    slug: "alpha",
    isActive: true,
    currentUserRole: TenantUserRoleType.Member,
    edition: TenantEdition.Free,
  };
  const owner = {
    ...member,
    id: "2",
    currentUserRole: TenantUserRoleType.Owner,
  };
  const inactive = { ...owner, id: "3", isActive: false };
  const workspaces = activeWorkspaces([inactive, member, owner]);
  assert.deepEqual(workspaces, [member, owner]);
  assert.equal(selectedWorkspace(workspaces, "2"), owner);
  assert.equal(selectedWorkspace(workspaces, "3"), member);
  assert.equal(selectedWorkspace(workspaces, "other-account"), member);
  assert.equal(selectedWorkspace([], "1"), undefined);
});

test("Navigation and shortcuts offer billing only to workspace owners", () => {
  const keys = (isOwner: boolean) =>
    getNavigationGroups(isOwner).flatMap((group) =>
      group.items.map((item) => item.key),
    );
  assert.deepEqual(
    portalModules.map((item) => item.key),
    ["qna", "planning", "integrations"],
  );
  assert.ok(keys(false).includes("members"));
  assert.ok(!keys(false).includes("billing"));
  assert.ok(keys(true).includes("billing"));
});

test("Source upload notifications require the documented numeric status and typed payload", () => {
  assert.equal(
    isSourceUploadStatusPayload({
      uploadStatus: SourceUploadStatus.Verified,
      storageKey: null,
      checksum: "abc",
    }),
    true,
  );
  for (const invalid of [
    null,
    {},
    { uploadStatus: "Verified" },
    { uploadStatus: 999 },
    { uploadStatus: SourceUploadStatus.Pending, checksum: 1 },
  ]) {
    assert.equal(isSourceUploadStatusPayload(invalid), false);
  }
});
