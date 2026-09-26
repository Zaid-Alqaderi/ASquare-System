import { departments } from "@/shared/config/departments.config";
import type { DepartmentId } from "@/shared/types";
import { DEPARTMENT_STATS } from "@/features/departments/data";
import { DepartmentHeader } from "./DepartmentHeader";
import { DepartmentTasks } from "./DepartmentTasks";
import { DepartmentTeam } from "./DepartmentTeam";

interface DepartmentProps {
  departmentId: DepartmentId;
}

export default function Department({ departmentId }: DepartmentProps) {
  const department = departments.find((item) => item.id === departmentId);

  if (!department) return null;

  return (
    <div className="space-y-6">
      <DepartmentHeader
        department={department}
        stats={DEPARTMENT_STATS[departmentId]}
      />
      <div className="grid gap-6 xl:grid-cols-2">
        <DepartmentTasks departmentId={departmentId} />
        <DepartmentTeam departmentId={departmentId} />
      </div>
    </div>
  );
}
