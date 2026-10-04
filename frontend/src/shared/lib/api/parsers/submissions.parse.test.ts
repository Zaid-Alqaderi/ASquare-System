import assert from "node:assert/strict";
import { test } from "node:test";
import {
  parseServiceRequestDetail,
  parseServiceRequestListResult,
} from "./submissions.parse";

const id = "11111111-1111-4111-8111-111111111111";
const dept = "10000000-0000-0000-0000-000000000002";

const detail = {
  id,
  referenceCode: "SR-1",
  departmentId: dept,
  serviceId: null,
  serviceTitle: null,
  requesterName: "Ada",
  email: "ada@example.com",
  phone: null,
  organization: null,
  requestTitle: "Need a site",
  detailedDescription: "Details",
  preferredTimeline: null,
  budgetRange: null,
  status: "Submitted",
  workflowVersion: 3,
  privacyConsentAt: "2026-09-01T10:00:00Z",
  privacyPolicyVersion: "1",
  createdAt: "2026-09-01T10:00:00Z",
  attachments: [],
  statusHistory: [],
};

test("parses a service request detail", () => {
  const parsed = parseServiceRequestDetail(detail);
  assert.equal(parsed.workflowVersion, 3);
  assert.equal(parsed.status, "Submitted");
});

test("rejects an unknown status", () => {
  assert.throws(() =>
    parseServiceRequestDetail({ ...detail, status: "Bogus" }),
  );
});

test("parses a list page", () => {
  const item = { ...detail };
  const parsed = parseServiceRequestListResult({
    page: 1,
    pageSize: 25,
    totalCount: 1,
    items: [item],
  });
  assert.equal(parsed.items[0].referenceCode, "SR-1");
});
