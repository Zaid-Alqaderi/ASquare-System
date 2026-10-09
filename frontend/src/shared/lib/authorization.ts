import type {
  CalendarEntryDetail,
  CalendarEntryType,
  LeaveApprovalStage,
  MyPermissions,
  RepositoryExternalLink,
  RepositoryFile,
  TaskDetail,
} from "@/shared/lib/api";

export const ROLE_CODES = {
  ceo: "CEO",
  administration: "Administration",
  headOfDepartment: "HeadOfDepartment",
} as const;

export const PERMISSION_CODES = {
  cmsEdit: "Cms.Edit",
  cmsPublish: "Cms.Publish",
  employeesView: "Employees.View",
  calendarClientMeetingsView: "Calendar.ClientMeetings.View",
  calendarProjectsManage: "Calendar.Projects.Manage",
  tasksViewAll: "Tasks.ViewAll",
  tasksAssignAny: "Tasks.AssignAny",
  projectsViewAll: "Projects.ViewAll",
  projectsManageAll: "Projects.ManageAll",
  filesManageAll: "Files.ManageAll",
  careersManageAll: "Careers.ManageAll",
  profilesEditAny: "Profiles.EditAny",
  credentialsAdminister: "Credentials.Administer",
} as const;

export const ADMINISTRATION_COMMITTEE_CODE = "ADMINISTRATION_COMMITTEE";
export const EVENTS_DEPARTMENT_ID = "10000000-0000-0000-0000-000000000003";

export function hasPermission(value: MyPermissions | null, code: string) {
  return value?.permissions.includes(code) ?? false;
}

export function hasRole(value: MyPermissions | null, roleCode: string) {
  return value?.roleCodes.includes(roleCode) ?? false;
}

export function hasScopedRole(
  value: MyPermissions | null,
  roleCode: string,
  departmentId: string,
) {
  return (
    value?.roles.some(
      (role) =>
        role.roleCode === roleCode && role.scopeDepartmentId === departmentId,
    ) ?? false
  );
}

export const isCeo = (value: MyPermissions | null) =>
  hasRole(value, ROLE_CODES.ceo);

export const isGlobalAdministration = (value: MyPermissions | null) =>
  value?.roles.some(
    (role) =>
      role.roleCode === ROLE_CODES.administration &&
      role.scopeDepartmentId === null,
  ) ?? false;

export const isAdministrationCommitteeMember = (
  value: MyPermissions | null,
) =>
  value?.organizationalGroupCodes.includes(ADMINISTRATION_COMMITTEE_CODE) ??
  false;

export const canViewEmployment = (value: MyPermissions | null) =>
  isCeo(value) || hasPermission(value, PERMISSION_CODES.employeesView);

/**
 * CEO, global Administration and Administration Committee see every submission; a department head sees only
 * service requests and career applications scoped to their own department (the backend filters the data - this
 * flag only controls whether the page/panel renders).
 */
export const canReviewSubmissions = (value: MyPermissions | null) =>
  isCeo(value) ||
  isGlobalAdministration(value) ||
  isAdministrationCommitteeMember(value) ||
  headDepartmentIds(value).size > 0;

export const canChangeSubmissionStatus = (value: MyPermissions | null) =>
  isCeo(value) || isGlobalAdministration(value);

/** SERVICES sidebar (Websites, API Ecosystem): CEO or company-wide Administration only. */
export const canAccessServicesSection = (value: MyPermissions | null) =>
  isCeo(value) || isGlobalAdministration(value);

export const canAccessWebsites = (value: MyPermissions | null) =>
  canAccessServicesSection(value);

/** API Ecosystem secrets surface is CEO-only on the backend (D-045). */
export const canAccessApiEcosystem = (value: MyPermissions | null) =>
  isCeo(value);

export const canAccessCms = (value: MyPermissions | null) =>
  isCeo(value) ||
  isGlobalAdministration(value) ||
  hasPermission(value, PERMISSION_CODES.cmsEdit) ||
  hasPermission(value, PERMISSION_CODES.cmsPublish);

export const headDepartmentIds = (value: MyPermissions | null) =>
  new Set(
    (value?.roles ?? [])
      .filter(
        (role) =>
          role.roleCode === ROLE_CODES.headOfDepartment &&
          role.scopeDepartmentId !== null,
      )
      .map((role) => role.scopeDepartmentId!),
  );

export const canManageCareers = (value: MyPermissions | null) =>
  isCeo(value) ||
  isGlobalAdministration(value) ||
  headDepartmentIds(value).size > 0 ||
  hasPermission(value, PERMISSION_CODES.careersManageAll);

export const canAccessCareers = (value: MyPermissions | null) =>
  canReviewSubmissions(value) || canManageCareers(value);

export const canCreateTasks = (value: MyPermissions | null) =>
  isCeo(value) ||
  isGlobalAdministration(value) ||
  headDepartmentIds(value).size > 0 ||
  hasPermission(value, PERMISSION_CODES.tasksAssignAny);

export const canViewAllTasks = (value: MyPermissions | null) =>
  isCeo(value) ||
  isGlobalAdministration(value) ||
  hasPermission(value, PERMISSION_CODES.tasksViewAll);

export const canAssignAnyTaskEmployee = (value: MyPermissions | null) =>
  isCeo(value) ||
  isGlobalAdministration(value) ||
  hasPermission(value, PERMISSION_CODES.tasksAssignAny);

export function canManageTask(
  value: MyPermissions | null,
  task: TaskDetail,
) {
  if (isCeo(value) || isGlobalAdministration(value)) return true;
  const departments = headDepartmentIds(value);
  return (
    task.assignments.length > 0 &&
    task.assignments.every(
      (assignment) =>
        assignment.assigneeDepartmentIdSnapshot !== null &&
        departments.has(assignment.assigneeDepartmentIdSnapshot),
    )
  );
}

export const canCancelTask = (
  value: MyPermissions | null,
  task: TaskDetail,
) => isCeo(value) || value?.employeeId === task.createdByEmployeeId;

export const canCreateProjects = (value: MyPermissions | null) =>
  isCeo(value) ||
  isGlobalAdministration(value) ||
  headDepartmentIds(value).size > 0 ||
  hasPermission(value, PERMISSION_CODES.projectsManageAll);

export const canManageFile = (
  value: MyPermissions | null,
  file: RepositoryFile,
) =>
  isCeo(value) ||
  value?.employeeId === file.ownerEmployeeId ||
  hasPermission(value, PERMISSION_CODES.filesManageAll);

export const canManageExternalLink = (
  value: MyPermissions | null,
  link: RepositoryExternalLink,
) =>
  isCeo(value) ||
  value?.employeeId === link.ownerEmployeeId ||
  hasPermission(value, PERMISSION_CODES.filesManageAll);

/**
 * UI gating only for the File Repository's visibility channels (D-049) - the backend re-checks every rule itself.
 * Administration Only is restricted to company-wide Administration and the CEO.
 */
export const canUseAdministrationOnlyChannel = (value: MyPermissions | null) =>
  isCeo(value) || isGlobalAdministration(value);

/** Whether the caller may view/publish into a given department's channel: its members, its HoD, Administration or the CEO. */
export const canUseDepartmentChannel = (
  value: MyPermissions | null,
  departmentId: string,
) =>
  isCeo(value) ||
  isGlobalAdministration(value) ||
  hasScopedRole(value, ROLE_CODES.headOfDepartment, departmentId) ||
  value?.activeDepartmentId === departmentId;

export const canViewClientMeetings = (value: MyPermissions | null) =>
  value !== null;

const isEventsHead = (value: MyPermissions | null) =>
  hasScopedRole(value, ROLE_CODES.headOfDepartment, EVENTS_DEPARTMENT_ID);

export const canManageAnyCalendarProject = (value: MyPermissions | null) =>
  isGlobalAdministration(value) ||
  hasPermission(value, PERMISSION_CODES.calendarProjectsManage);

export const canCreateCompanyWideCalendarProject = (
  value: MyPermissions | null,
) => isCeo(value) || canManageAnyCalendarProject(value);

export function calendarCreateDepartmentIds(
  value: MyPermissions | null,
  entryType: CalendarEntryType,
) {
  if (
    isCeo(value) ||
    isGlobalAdministration(value) ||
    (entryType === "Project" && canManageAnyCalendarProject(value))
  ) {
    return null;
  }
  return headDepartmentIds(value);
}

export function canCreateCalendarEntryType(
  value: MyPermissions | null,
  entryType: CalendarEntryType,
) {
  if (isCeo(value) || isGlobalAdministration(value)) return true;
  switch (entryType) {
    case "DepartmentMeeting":
      return headDepartmentIds(value).size > 0;
    case "EventDate":
      return isEventsHead(value);
    case "Project":
      return headDepartmentIds(value).size > 0 || canManageAnyCalendarProject(value);
    case "ClientMeeting":
      return isAdministrationCommitteeMember(value);
    case "OnSiteMeeting":
      return false;
  }
}

export const canCreateAnyCalendarEntry = (value: MyPermissions | null) =>
  ([
    "DepartmentMeeting",
    "EventDate",
    "Project",
    "ClientMeeting",
    "OnSiteMeeting",
  ] as const).some((entryType) => canCreateCalendarEntryType(value, entryType));

/**
 * Once created, meetings (DepartmentMeeting, ClientMeeting, OnSiteMeeting) can only be edited or cancelled by
 * the CEO or company-wide Administration - not even by the department head / committee member who created
 * them. Projects and Events keep their self-management rules.
 */
export function canManageCalendarEntry(
  value: MyPermissions | null,
  entry: CalendarEntryDetail,
) {
  if (isCeo(value) || isGlobalAdministration(value)) return true;
  const departmentId = entry.department?.id ?? null;
  switch (entry.entryType) {
    case "DepartmentMeeting":
      return false;
    case "EventDate":
      return isEventsHead(value);
    case "Project":
      return (
        canManageAnyCalendarProject(value) ||
        (departmentId !== null &&
          hasScopedRole(value, ROLE_CODES.headOfDepartment, departmentId))
      );
    case "ClientMeeting":
      return false;
    case "OnSiteMeeting":
      return false;
  }
}

const MEETING_DETAILS_ELIGIBLE_TYPES: readonly CalendarEntryType[] = [
  "DepartmentMeeting",
  "ClientMeeting",
  "OnSiteMeeting",
];

/** Anyone who sits above at least one employee in the leave approval chain: a HOD, Administration or the CEO. */
export const canReviewLeaveRequests = (value: MyPermissions | null) =>
  isCeo(value) || isGlobalAdministration(value) || headDepartmentIds(value).size > 0;

/** Mirrors the backend's `LeaveAuthorization.CanDecideStage`: approval always moves upward. */
export function canDecideLeaveStage(
  value: MyPermissions | null,
  departmentId: string,
  stage: LeaveApprovalStage,
) {
  switch (stage) {
    case "HOD":
      return hasScopedRole(value, ROLE_CODES.headOfDepartment, departmentId);
    case "Administration":
      return isGlobalAdministration(value) || isCeo(value);
    case "CEO":
      return isCeo(value);
  }
}

/** Meeting details belong to the meeting's participants: CEO, Administration, or any active participant can add to them. */
export function canManageMeetingDetails(
  value: MyPermissions | null,
  entry: CalendarEntryDetail,
) {
  if (isCeo(value) || isGlobalAdministration(value)) return true;
  if (!MEETING_DETAILS_ELIGIBLE_TYPES.includes(entry.entryType)) return false;
  return (
    value?.employeeId != null &&
    entry.internalParticipants.some(
      (participant) => participant.employeeId === value.employeeId,
    )
  );
}
