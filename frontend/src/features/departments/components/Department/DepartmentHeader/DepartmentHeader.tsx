import { Stat } from "@/shared/components/ui";
import type { Department } from "@/shared/types";
import { DEPARTMENT_CONTENT } from "@/features/departments/content";
import type { DepartmentStats } from "@/features/departments/types";

interface DepartmentHeaderProps {
  department: Department;
  stats: DepartmentStats;
}

export default function DepartmentHeader({
  department,
  stats,
}: DepartmentHeaderProps) {
  const labels = DEPARTMENT_CONTENT.stats;

  return (
    <div
      className="rounded-xl border border-t-4 border-asquare-border bg-asquare-panel p-6 shadow-card"
      style={{ borderTopColor: department.color }}
    >
      <p className="text-sm text-muted">{department.description}</p>
      <div className="mt-6 grid grid-cols-2 gap-4 sm:grid-cols-4">
        <Stat label={labels.teamMembers} value={String(stats.teamMembers)} />
        <Stat label={labels.activeTasks} value={String(stats.activeTasks)} />
        <Stat label={labels.projects} value={String(stats.projects)} />
        <Stat
          label={labels.meetingsThisWeek}
          value={String(stats.meetingsThisWeek)}
        />
      </div>
    </div>
  );
}
