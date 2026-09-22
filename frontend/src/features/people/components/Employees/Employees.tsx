"use client";

import { Panel, PageTitle } from "@/shared/components/ui";
import { EMPLOYEES_CONTENT } from "@/features/people/content";
import { useEmployeesFilter } from "@/features/people/hooks";
import { USERS } from "@/features/people/data";
import { EmployeesSummary } from "./EmployeesSummary";
import { EmployeesTable } from "./EmployeesTable";
import { EmployeesToolbar } from "./EmployeesToolbar";

export default function Employees() {
  const { query, setQuery, department, setDepartment, visibleUsers } =
    useEmployeesFilter(USERS);

  return (
    <div className="space-y-6">
      <EmployeesSummary users={USERS} />
      <Panel
        title={<PageTitle page="employees">{EMPLOYEES_CONTENT.title}</PageTitle>}
        sub={EMPLOYEES_CONTENT.sub}
      >
        <div className="border-t border-asquare-border p-4 sm:px-5">
          <EmployeesToolbar
            query={query}
            onQueryChange={setQuery}
            department={department}
            onDepartmentChange={setDepartment}
          />
        </div>
        <EmployeesTable users={visibleUsers} />
      </Panel>
    </div>
  );
}
