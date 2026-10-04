import type { CalendarEntryListItem } from "@/shared/lib/api/types/calendar.types";
import type { TaskDetail } from "@/shared/lib/api/types/tasks.types";

const ACTIVE_ASSIGNMENT = ["PendingAcceptance", "Accepted", "InProgress"];
const CLOSED_WORKFLOW = ["Completed", "Rejected", "Cancelled"];

/** yyyy-MM-dd of a date in the viewer's zone. */
export const localDayKey = (date: Date) =>
  `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;

/** Tasks where I still hold a live assignment: overdue first, then nearest deadline. The caller slices for previews. */
export function selectMyTasks(
  tasks: TaskDetail[],
  employeeId: string,
): TaskDetail[] {
  return tasks
    .filter(
      (task) =>
        task.cancelledAt === null &&
        task.archivedAt === null &&
        !CLOSED_WORKFLOW.includes(task.workflowStatus) &&
        task.assignments.some(
          (assignment) =>
            assignment.assigneeEmployeeId === employeeId &&
            ACTIVE_ASSIGNMENT.includes(assignment.status),
        ),
    )
    .sort((a, b) => {
      const overdue =
        Number(b.timelineStatus === "Overdue") -
        Number(a.timelineStatus === "Overdue");
      return overdue || Date.parse(a.deadlineAt) - Date.parse(b.deadlineAt);
    });
}

/**
 * Projects have no member list, so "mine" means the ones that apply to me: company-wide projects plus my own
 * department's. Only projects that have not finished, running ones first and then by nearest end date.
 */
export function selectMyProjects(
  projects: CalendarEntryListItem[],
  departmentId: string | null,
  today: string,
): CalendarEntryListItem[] {
  return projects
    .filter(
      (project) =>
        project.entryType === "Project" &&
        project.status === "Scheduled" &&
        project.startDate !== null &&
        (project.endDate ?? project.startDate) >= today &&
        (project.projectScope === "CompanyWide" ||
          (departmentId !== null && project.department?.id === departmentId)),
    )
    .sort((a, b) => {
      const running =
        Number((b.startDate ?? "") <= today) -
        Number((a.startDate ?? "") <= today);
      return (
        running ||
        (a.endDate ?? a.startDate ?? "").localeCompare(
          b.endDate ?? b.startDate ?? "",
        ) ||
        (a.startDate ?? "").localeCompare(b.startDate ?? "")
      );
    });
}
