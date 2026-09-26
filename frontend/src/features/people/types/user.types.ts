import type { DepartmentId, Role } from "@/shared/types";

export interface User {
  id: string;
  name: string;
  initials: string;
  email: string;
  role: Role;
  department: DepartmentId;
  title: string;
  points: number;
  leave?: string;
}
