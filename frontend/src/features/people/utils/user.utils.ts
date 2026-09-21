import type { DepartmentId } from "@/shared/types";
import type { User } from "../types";

export function getUsersByDepartment(
  users: User[],
  department: DepartmentId,
): User[] {
  return users.filter((user) => user.department === department);
}
