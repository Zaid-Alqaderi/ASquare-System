export interface ProfileDepartment {
  id: string;
  code: string;
  displayName: string;
}

export interface ProfileListItem {
  employeeId: string;
  displayName: string;
  workEmail: string;
  department: ProfileDepartment | null;
  jobTitle: string | null;
  professionalBiography: string | null;
  workPhone: string | null;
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
