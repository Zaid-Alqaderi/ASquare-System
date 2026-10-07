import assert from "node:assert/strict";
import { test } from "node:test";
import {
  parseVendorCapabilities,
  parseVendorDetail,
  parseVendorListResult,
} from "./vendors.parse";

const id = "11111111-1111-4111-8111-111111111111";
const employeeId = "22222222-2222-4222-8222-222222222222";
const at = "2026-09-01T10:00:00Z";

const departmentId = "10000000-0000-0000-0000-000000000001";

const summary = {
  id,
  departmentId,
  displayName: "Acme Catering",
  category: "Catering",
  status: "Active",
  isArchived: false,
  archivedAt: null,
  createdAt: at,
  updatedAt: at,
  contactCount: 1,
  serviceOfferingCount: 0,
  linkCount: 2,
};

const detail = {
  id,
  departmentId,
  displayName: "Acme Catering",
  category: "Catering",
  description: null,
  address: "Riyadh",
  internalNotes: "Prefers email",
  status: "Inactive",
  isArchived: true,
  createdByEmployeeId: employeeId,
  createdAt: at,
  updatedAt: at,
  archivedAt: at,
  archivedByEmployeeId: employeeId,
  rowVersion: "33333333-3333-4333-8333-333333333333",
  contacts: [
    {
      id: "44444444-4444-4444-8444-444444444444",
      fullName: "Sara",
      jobTitle: null,
      email: "sara@example.com",
      phoneNumber: null,
      isPrimary: true,
      createdAt: at,
      updatedAt: at,
    },
  ],
  serviceOfferings: [],
  links: [
    {
      id: "55555555-5555-4555-8555-555555555555",
      linkType: "Website",
      url: "https://example.com",
      createdAt: at,
    },
  ],
};

test("parses capabilities", () => {
  const department = {
    departmentId,
    code: "IT_SOLUTIONS",
    label: "IT",
    canView: true,
    canOpen: false,
    canManage: false,
  };
  assert.deepEqual(parseVendorCapabilities({ departments: [department] }), {
    departments: [department],
  });
});

test("rejects a department capability with a missing flag", () => {
  assert.throws(() =>
    parseVendorCapabilities({
      departments: [
        { departmentId, code: "IT_SOLUTIONS", label: "IT", canView: true },
      ],
    }),
  );
});

test("parses a vendor list of summaries", () => {
  const parsed = parseVendorListResult({
    items: [summary],
    page: 1,
    pageSize: 50,
    totalCount: 1,
  });
  assert.equal(parsed.items[0].linkCount, 2);
  assert.equal(parsed.totalCount, 1);
});

test("parses a vendor detail with children", () => {
  const parsed = parseVendorDetail(detail);
  assert.equal(parsed.status, "Inactive");
  assert.equal(parsed.contacts[0].isPrimary, true);
  assert.equal(parsed.links[0].url, "https://example.com");
});

test("rejects an unknown vendor status", () => {
  assert.throws(() => parseVendorDetail({ ...detail, status: "Archived" }));
});
