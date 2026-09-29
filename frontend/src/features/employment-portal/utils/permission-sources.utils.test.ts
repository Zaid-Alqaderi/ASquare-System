import assert from "node:assert/strict";
import { test } from "node:test";
import type { PermissionDefinition } from "../../../shared/lib/api/types/employment.types";
import {
  buildPermissionSources,
  countSourcedPermissions,
  extraGrantCodes,
  type CommitteeGrantInput,
} from "./permission-sources.utils";

const catalog: PermissionDefinition[] = [
  { code: "Cms.Edit", module: "Cms", displayName: "Edit content", description: "d" },
  { code: "Cms.Publish", module: "Cms", displayName: "Publish content", description: "d" },
  { code: "Vendors.View", module: "Vendors", displayName: "View vendors", description: "d" },
  { code: "Tasks.ViewAll", module: "Tasks", displayName: "View all tasks", description: "d" },
];

const committee = (overrides: Partial<CommitteeGrantInput>): CommitteeGrantInput => ({
  committeeId: "c1",
  displayName: "Content",
  isActive: true,
  committeePermissionCodes: [],
  memberPermissionCodes: [],
  ...overrides,
});

test("groups by catalog module order and labels committee vs individual sources", () => {
  const groups = buildPermissionSources(
    [
      committee({
        committeeId: "c1",
        displayName: "Content",
        committeePermissionCodes: ["Vendors.View", "Cms.Edit"],
        memberPermissionCodes: ["Cms.Publish"],
      }),
      committee({
        committeeId: "c2",
        displayName: "Admin",
        committeePermissionCodes: ["Cms.Edit"],
      }),
    ],
    catalog,
  );

  assert.deepEqual(
    groups.map((group) => group.module),
    ["Cms", "Vendors"],
  );
  const cms = groups[0].permissions;
  assert.deepEqual(
    cms.map((permission) => permission.code),
    ["Cms.Edit", "Cms.Publish"],
  );
  assert.deepEqual(
    cms[0].sources.map((source) => `${source.kind}:${source.committeeName}`),
    ["committee:Admin", "committee:Content"],
  );
  assert.deepEqual(cms[1].sources, [
    { kind: "individual", committeeId: "c1", committeeName: "Content" },
  ]);
  assert.equal(cms[0].displayName, "Edit content");
  assert.equal(countSourcedPermissions(groups), 3);
});

test("inactive committees contribute nothing", () => {
  const groups = buildPermissionSources(
    [
      committee({
        isActive: false,
        committeePermissionCodes: ["Tasks.ViewAll"],
        memberPermissionCodes: ["Cms.Edit"],
      }),
    ],
    catalog,
  );
  assert.deepEqual(groups, []);
});

test("a code granted both ways lists committee first, and unknown codes fall into Other", () => {
  const groups = buildPermissionSources(
    [
      committee({
        committeePermissionCodes: ["Cms.Edit"],
        memberPermissionCodes: ["Cms.Edit", "Legacy.Code"],
      }),
    ],
    catalog,
  );
  assert.deepEqual(
    groups.map((group) => group.module),
    ["Cms", "Other"],
  );
  assert.deepEqual(
    groups[0].permissions[0].sources.map((source) => source.kind),
    ["committee", "individual"],
  );
  assert.equal(groups[1].permissions[0].displayName, "Legacy.Code");
});

test("extraGrantCodes strips inherited and duplicate codes", () => {
  assert.deepEqual(
    extraGrantCodes(["Cms.Edit"], ["Vendors.View", "Cms.Edit", "Vendors.View", "Cms.Publish"]),
    ["Cms.Publish", "Vendors.View"],
  );
  assert.deepEqual(extraGrantCodes([], []), []);
});
