export interface ProfileDepartment {
  id: string;
  code: string;
  displayName: string;
}

/** Mirrors the backend's `Gender` ("Female" / "Male"); null when never recorded. Drives the default avatar picture. */
export type ProfileGender = "Female" | "Male";

export interface ProfileListItem {
  employeeId: string;
  displayName: string;
  workEmail: string;
  department: ProfileDepartment | null;
  jobTitle: string | null;
  professionalBiography: string | null;
  workPhone: string | null;
  gender: ProfileGender | null;
}

export interface ProfileDetail {
  employeeId: string;
  displayName: string;
  workEmail: string;
  department: ProfileDepartment | null;
  jobTitle: string | null;
  professionalBiography: string | null;
  workPhone: string | null;
  rowVersion: string;
  gender: ProfileGender | null;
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
