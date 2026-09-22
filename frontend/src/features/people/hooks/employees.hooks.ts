"use client";

import { useMemo, useState } from "react";
import type { User } from "@/features/people/types";
import type { DepartmentId } from "@/shared/types";

export type EmployeeDepartmentFilter = DepartmentId | "all";

/** Search text and department filter state for the people directory. */
export function useEmployeesFilter(users: User[]) {
  const [query, setQuery] = useState("");
  const [department, setDepartment] =
    useState<EmployeeDepartmentFilter>("all");

  const visibleUsers = useMemo(() => {
    const needle = query.trim().toLowerCase();
    return users.filter(
      (user) =>
        (department === "all" || user.department === department) &&
        (!needle ||
          [user.name, user.email, user.title].some((field) =>
            field.toLowerCase().includes(needle),
          )),
    );
  }, [users, query, department]);

  return { query, setQuery, department, setDepartment, visibleUsers };
}
