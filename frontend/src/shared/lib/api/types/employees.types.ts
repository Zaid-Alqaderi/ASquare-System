export type EmployeeStatus =
  | "Pending"
  | "Active"
  | "Suspended"
  | "Locked"
  | "Disabled"
  | "Offboarded";

export interface EmployeeDirectoryItem {
  employeeId: string;
  email: string;
  firstName: string;
  lastName: string;
  status: EmployeeStatus;
  departmentId: string | null;
  lastActivationSentAt: string | null;
}

export interface CreateEmployeeInput {
  email: string;
  firstName: string;
  lastName: string;
  departmentId: string | null;
}

export interface CreateEmployeeResult {
  employeeId: string;
  email: string;
  status: EmployeeStatus;
}

export interface UpdateEmployeeInput {
  firstName: string;
  lastName: string;
  departmentId: string | null;
  email: string;
}
