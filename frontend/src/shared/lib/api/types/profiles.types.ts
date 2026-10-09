export interface ProfileDepartment {
  id: string;
  code: string;
  displayName: string;
}

/** Mirrors the backend's `Gender` ("Female" / "Male"); null when never recorded. Drives the default avatar picture. */
export type ProfileGender = "Female" | "Male";

export interface ProfileListItem {
  employeeId: string;
  username: string;
  displayName: string;
  /** Null when the viewer isn't authorized to see this colleague's contact info (outside their department, no Employees.View). */
  workEmail: string | null;
  department: ProfileDepartment | null;
  jobTitle: string | null;
  professionalBiography: string | null;
  workPhone: string | null;
  gender: ProfileGender | null;
}

export interface ProfileDetail {
  employeeId: string;
  username: string;
  displayName: string;
  /** Null when the viewer isn't authorized to see this colleague's contact info (outside their department, no Employees.View). */
  workEmail: string | null;
  department: ProfileDepartment | null;
  jobTitle: string | null;
  professionalBiography: string | null;
  workPhone: string | null;
  rowVersion: string;
  gender: ProfileGender | null;
}

/**
 * A colleague's profile as seen by any other authenticated employee at the public profile route
 * (`/{username}`). Deliberately excludes `workEmail`, `workPhone`, and `rowVersion` — see `PublicProfileDto`
 * on the backend.
 */
export interface PublicProfile {
  employeeId: string;
  username: string;
  displayName: string;
  department: ProfileDepartment | null;
  jobTitle: string | null;
  professionalBiography: string | null;
  gender: ProfileGender | null;
  hireYear: number | null;
}

export interface ProfileListResult {
  page: number;
  pageSize: number;
  totalCount: number;
  items: ProfileListItem[];
}

export interface ProfileListQuery {
  page?: number;
  pageSize?: number;
  departmentId?: string | null;
  search?: string | null;
}

export interface ProfilePatchInput {
  professionalBiography?: string | null;
  workPhone?: string | null;
  rowVersion: string;
}

/** One thing the caller did, from Shared Audit. Deliberately carries no module data (no before/after snapshots). */
export interface ProfileActivityItem {
  id: string;
  occurredAt: string;
  moduleCode: string;
  /** PascalCase audit code, e.g. "TaskCreated". */
  actionCode: string;
  resourceType: string;
  resourceId: string | null;
}

export interface ProfileActivityResult {
  page: number;
  pageSize: number;
  totalCount: number;
  items: ProfileActivityItem[];
}

export interface ProfileActivityQuery {
  page?: number;
  pageSize?: number;
}
