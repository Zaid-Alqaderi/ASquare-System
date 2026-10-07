import assert from "node:assert/strict";
import test from "node:test";
import type {
  MyPermissions,
  RepositoryFile,
  TaskDetail,
} from "./api";
import {
  ADMINISTRATION_COMMITTEE_CODE,
  canAccessApiEcosystem,
  canAccessCareers,
  canAccessServicesSection,
  canAccessWebsites,
  canCancelTask,
  canChangeSubmissionStatus,
  canCreateCalendarEntryType,
  canCreateTasks,
  canManageFile,
  canManageTask,
  canReviewSubmissions,
  canViewAllTasks,
  canViewEmployment,
} from "./authorization";

const employeeId = "00000000-0000-0000-0000-000000000001";
const marketingId = "10000000-0000-0000-0000-000000000001";
const eventsId = "10000000-0000-0000-0000-000000000003";

const context = (
  changes: Partial<MyPermissions> = {},
): MyPermissions => ({
  employeeId,
  permissions: [],
  roleCodes: ["Employee"],
  activeDepartmentId: marketingId,
  roles: [{ roleCode: "Employee", scopeDepartmentId: null }],
  organizationalGroupCodes: [],
  ...changes,
});

test("submission access includes global Administration and department heads, while committee and head access remain read-only", () => {
  const regular = context();
  const committee = context({
    organizationalGroupCodes: [ADMINISTRATION_COMMITTEE_CODE],
  });
  const administration = context({
    roleCodes: ["Administration"],
    roles: [{ roleCode: "Administration", scopeDepartmentId: null }],
  });
  const ceo = context({
    roleCodes: ["CEO"],
    roles: [{ roleCode: "CEO", scopeDepartmentId: null }],
  });
  const head = context({
    roleCodes: ["HeadOfDepartment"],
    roles: [{ roleCode: "HeadOfDepartment", scopeDepartmentId: marketingId }],
  });

  assert.equal(canReviewSubmissions(regular), false);
  assert.equal(canReviewSubmissions(committee), true);
  assert.equal(canChangeSubmissionStatus(committee), false);
  assert.equal(canReviewSubmissions(administration), true);
  assert.equal(canChangeSubmissionStatus(administration), true);
  assert.equal(canChangeSubmissionStatus(ceo), true);
  assert.equal(canReviewSubmissions(head), true);
  assert.equal(canChangeSubmissionStatus(head), false);
});

test("additive grants reveal only their matching capabilities", () => {
  const employeeViewer = context({ permissions: ["Employees.View"] });
  assert.equal(canViewEmployment(employeeViewer), true);
  assert.equal(canReviewSubmissions(employeeViewer), false);
  assert.equal(canAccessCareers(employeeViewer), false);
});

test("career navigation supports reviewers, scoped heads and additive managers", () => {
  const committee = context({
    organizationalGroupCodes: [ADMINISTRATION_COMMITTEE_CODE],
  });
  const head = context({
    roleCodes: ["HeadOfDepartment"],
    roles: [
      { roleCode: "HeadOfDepartment", scopeDepartmentId: marketingId },
    ],
  });
  const manager = context({ permissions: ["Careers.ManageAll"] });

  assert.equal(canAccessCareers(context()), false);
  assert.equal(canAccessCareers(committee), true);
  assert.equal(canAccessCareers(head), true);
  assert.equal(canAccessCareers(manager), true);
});

test("SERVICES section is CEO or global Administration; API ecosystem stays CEO-only", () => {
  const ceo = context({
    roleCodes: ["CEO"],
    roles: [{ roleCode: "CEO", scopeDepartmentId: null }],
  });
  const administration = context({
    roleCodes: ["Administration"],
    roles: [{ roleCode: "Administration", scopeDepartmentId: null }],
  });
  const scopedAdministration = context({
    roleCodes: ["Administration"],
    roles: [
      { roleCode: "Administration", scopeDepartmentId: marketingId },
    ],
  });
  const permissionHolder = context({
    permissions: ["Credentials.Administer"],
  });

  assert.equal(canAccessServicesSection(ceo), true);
  assert.equal(canAccessServicesSection(administration), true);
  assert.equal(canAccessServicesSection(scopedAdministration), false);
  assert.equal(canAccessServicesSection(context()), false);
  assert.equal(canAccessWebsites(administration), true);
  assert.equal(canAccessApiEcosystem(ceo), true);
  assert.equal(canAccessApiEcosystem(administration), false);
  assert.equal(canAccessApiEcosystem(permissionHolder), false);
});

test("head task management requires every assignment snapshot in scope", () => {
  const head = context({
    roleCodes: ["HeadOfDepartment"],
    roles: [
      { roleCode: "HeadOfDepartment", scopeDepartmentId: marketingId },
    ],
  });
  const task = {
    createdByEmployeeId: "00000000-0000-0000-0000-000000000099",
    assignments: [
      { assigneeDepartmentIdSnapshot: marketingId },
    ],
  } as TaskDetail;

  assert.equal(canCreateTasks(head), true);
  assert.equal(canViewAllTasks(head), false);
  assert.equal(canManageTask(head, task), true);
  assert.equal(
    canManageTask(head, {
      ...task,
      assignments: [
        ...task.assignments,
        { assigneeDepartmentIdSnapshot: eventsId } as TaskDetail["assignments"][number],
      ],
    }),
    false,
  );
  assert.equal(canCancelTask(head, task), false);
});

test("owners manage their files while unrelated employees do not", () => {
  const owned = { ownerEmployeeId: employeeId } as RepositoryFile;
  const other = {
    ownerEmployeeId: "00000000-0000-0000-0000-000000000099",
  } as RepositoryFile;

  assert.equal(canManageFile(context(), owned), true);
  assert.equal(canManageFile(context(), other), false);
  assert.equal(
    canManageFile(context({ permissions: ["Files.ManageAll"] }), other),
    true,
  );
});

test("calendar create choices follow scoped role rules", () => {
  const marketingHead = context({
    roleCodes: ["HeadOfDepartment"],
    roles: [
      { roleCode: "HeadOfDepartment", scopeDepartmentId: marketingId },
    ],
  });
  const eventsHead = context({
    roleCodes: ["HeadOfDepartment"],
    roles: [{ roleCode: "HeadOfDepartment", scopeDepartmentId: eventsId }],
  });

  assert.equal(
    canCreateCalendarEntryType(marketingHead, "DepartmentMeeting"),
    true,
  );
  assert.equal(canCreateCalendarEntryType(marketingHead, "EventDate"), false);
  assert.equal(canCreateCalendarEntryType(eventsHead, "EventDate"), true);
  assert.equal(canCreateCalendarEntryType(marketingHead, "OnSiteMeeting"), false);
});
