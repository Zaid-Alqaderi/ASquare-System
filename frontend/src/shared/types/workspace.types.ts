export type Role =
  | "ADMIN"
  | "MANAGEMENT"
  | "DEPARTMENT_MANAGER"
  | "EMPLOYEE"
  | "FREELANCER";
export type DepartmentId = "marketing" | "it" | "events";

export interface Department {
  id: DepartmentId;
  name: string;
  description: string;
  color: string;
}
