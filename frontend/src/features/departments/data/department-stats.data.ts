import type { DepartmentId } from "@/shared/types";
import type { DepartmentStats } from "@/features/departments/types";

export const DEPARTMENT_STATS: Record<DepartmentId, DepartmentStats> = {
  marketing: {
    teamMembers: 9,
    activeTasks: 17,
    projects: 7,
    meetingsThisWeek: 3,
  },
  it: { teamMembers: 9, activeTasks: 14, projects: 8, meetingsThisWeek: 3 },
  events: {
    teamMembers: 12,
    activeTasks: 14,
    projects: 7,
    meetingsThisWeek: 3,
  },
};
