import assert from "node:assert/strict";
import { test } from "node:test";
import {
  emptyContact,
  emptyLink,
  toCreateInput,
  toUpdateInput,
  toVendorForm,
  validateVendorForm,
  vendorActions,
} from "./vendor-actions.utils";

const active = { isArchived: false };
const archived = { isArchived: true };

const departmentId = "10000000-0000-0000-0000-000000000001";
const caps = (
  overrides: Partial<{ canView: boolean; canOpen: boolean; canManage: boolean }>,
) => ({
  departmentId,
  code: "IT_SOLUTIONS",
  label: "IT",
  canView: false,
  canOpen: false,
  canManage: false,
  ...overrides,
});

test("no capabilities offers nothing", () => {
  assert.deepEqual(vendorActions(null, active), {
    open: false,
    create: false,
    edit: false,
    archive: false,
    restore: false,
  });
});

test("view only cannot open or manage", () => {
  const actions = vendorActions(caps({ canView: true }), active);
  assert.equal(actions.open, false);
  assert.equal(actions.create, false);
  assert.equal(actions.edit, false);
});

test("open can open but not manage", () => {
  const actions = vendorActions(
    caps({ canView: true, canOpen: true }),
    active,
  );
  assert.equal(actions.open, true);
  assert.equal(actions.create, false);
  assert.equal(actions.archive, false);
});

test("manage edits and archives an active vendor", () => {
  const manage = caps({ canView: true, canOpen: true, canManage: true });
  assert.deepEqual(vendorActions(manage, active), {
    open: true,
    create: true,
    edit: true,
    archive: true,
    restore: false,
  });
});

test("manage only restores an archived vendor", () => {
  const manage = caps({ canView: true, canOpen: true, canManage: true });
  assert.deepEqual(vendorActions(manage, archived), {
    open: true,
    create: true,
    edit: false,
    archive: false,
    restore: true,
  });
});

test("validation catches missing name, two primaries and non-https links", () => {
  const form = toVendorForm(null);
  assert.equal(validateVendorForm(form), "Name is required.");
  form.displayName = "Acme";
  form.category = "Catering";
  assert.equal(validateVendorForm(form), null);

  form.contacts = [
    { ...emptyContact(), fullName: "A", isPrimary: true },
    { ...emptyContact(), fullName: "B", isPrimary: true },
  ];
  assert.equal(validateVendorForm(form), "Only one contact can be primary.");
  form.contacts[1].isPrimary = false;

  form.links = [{ ...emptyLink(), linkType: "Website", url: "http://x.test" }];
  assert.equal(
    validateVendorForm(form),
    "Links must be full https:// addresses.",
  );
});

test("create omits child ids and update keeps existing ones", () => {
  const form = toVendorForm(null);
  form.displayName = "  Acme  ";
  form.category = "Catering";
  form.contacts = [
    { ...emptyContact(), id: "existing", fullName: "A", email: " " },
    { ...emptyContact(), fullName: "B" },
  ];

  const created = toCreateInput(form, departmentId);
  assert.equal(created.displayName, "Acme");
  assert.equal(created.departmentId, departmentId);
  assert.equal("id" in created.contacts[0], false);
  assert.equal(created.contacts[0].email, null);

  const updated = toUpdateInput(form, "rv");
  assert.equal(updated.rowVersion, "rv");
  assert.equal(updated.contacts[0].id, "existing");
  assert.equal("id" in updated.contacts[1], false);
});
