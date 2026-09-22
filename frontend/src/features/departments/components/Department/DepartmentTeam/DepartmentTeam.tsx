import { USERS, getUsersByDepartment } from "@/features/people";
import { PageTitle, Panel } from "@/shared/components/ui";
import type { DepartmentId } from "@/shared/types";
import { DEPARTMENT_CONTENT } from "@/features/departments/content";

interface DepartmentTeamProps {
  departmentId: DepartmentId;
}

export default function DepartmentTeam({ departmentId }: DepartmentTeamProps) {
  return (
    <Panel
      title={
        <PageTitle page="employees">{DEPARTMENT_CONTENT.teamTitle}</PageTitle>
      }
      sub={DEPARTMENT_CONTENT.teamSub}
    >
      <div className="divide-y divide-asquare-border px-5">
        {getUsersByDepartment(USERS, departmentId).map((user) => (
          <div className="flex items-center justify-between py-3" key={user.id}>
            <div>
              <p className="font-medium">{user.name}</p>
              <p className="text-xs text-subtle">{user.title}</p>
            </div>
            <span className="text-xs font-medium text-asquare-primary">
              {user.points} {DEPARTMENT_CONTENT.pointsSuffix}
            </span>
          </div>
        ))}
      </div>
    </Panel>
  );
}
