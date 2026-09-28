import type { CalendarEntryListItem } from "@/shared/lib/api/types/calendar.types";
import type {
  TaskAssignment,
  TaskDetail,
} from "@/shared/lib/api/types/tasks.types";
import type { DepartmentId } from "@/shared/types/workspace.types";
// Relative on purpose: these are value imports/re-exports, and the node test build does not resolve the "@/" alias.
import { SEEDED_DEPARTMENTS } from "../../../shared/components/data-panels/departments";
import type { DashboardMetric } from "../types/dashboard-metric.types";
// The paging loop itself is a generic API concern, not a dashboard one - it now lives in shared/lib/api and is
// re-exported here so this module's existing importers (useDashboardData.ts) need no change.
import type { CollectedList } from "../../../shared/lib/api/pagination";
export { collectPages, type CollectedList } from "../../../shared/lib/api/pagination";

/** Page cap when collecting a list; anything beyond it is reported as truncated instead of silently dropped. */
export const DASHBOARD_MAX_PAGES = 5;
export const DASHBOARD_PAGE_SIZE = 100;

const CLOSED_WORKFLOW = ["Completed", "Rejected", "Cancelled"];
const ACTIVE_ASSIGNMENT = ["PendingAcceptance", "Accepted", "InProgress"];
const MEETING_TYPES = ["DepartmentMeeting", "ClientMeeting", "OnSiteMeeting"];

const pad = (value: number) => String(value).padStart(2, "0");

/** yyyy-MM-dd of a date in the viewer's zone. */
export const localDayKey = (date: Date) =>
  `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;

const parseDayKey = (key: string) => {
  const [year, month, day] = key.split("-").map(Number);
  return new Date(year, month - 1, day);
};

export const departmentKeyOf = (
  departmentId: string | null | undefined,
): DepartmentId | null =>
  SEEDED_DEPARTMENTS.find((department) => department.id === departmentId)
    ?.key ?? null;

export const isOpenTask = (task: TaskDetail) =>
  task.cancelledAt === null &&
  task.archivedAt === null &&
  !CLOSED_WORKFLOW.includes(task.workflowStatus);

export const activeAssignments = (task: TaskDetail): TaskAssignment[] =>
  task.assignments.filter((assignment) =>
    ACTIVE_ASSIGNMENT.includes(assignment.status),
  );

/** Departments an open task belongs to, taken from its live assignments (a task has no department of its own). */
export function taskDepartmentKeys(task: TaskDetail): DepartmentId[] {
  const keys = new Set<DepartmentId>();
  for (const assignment of activeAssignments(task)) {
    const key = departmentKeyOf(assignment.assigneeDepartmentIdSnapshot);
    if (key) keys.add(key);
  }
  return [...keys];
}

/** Open tasks first by "overdue", then by nearest deadline. */
export function selectAttentionTasks(
  tasks: TaskDetail[],
  limit: number,
): TaskDetail[] {
  return tasks
    .filter(isOpenTask)
    .sort((a, b) => {
      const overdue =
        Number(b.timelineStatus === "Overdue") -
        Number(a.timelineStatus === "Overdue");
      return overdue || Date.parse(a.deadlineAt) - Date.parse(b.deadlineAt);
    })
    .slice(0, limit);
}

/** Projects are all-day calendar entries; active means today falls inside the date range. */
export function isActiveProject(project: CalendarEntryListItem, today: string) {
  if (project.status !== "Scheduled" || !project.startDate) return false;
  return (
    project.startDate <= today &&
    today <= (project.endDate ?? project.startDate)
  );
}

export function isUpcomingProject(
  project: CalendarEntryListItem,
  today: string,
) {
  return (
    project.status === "Scheduled" &&
    project.startDate !== null &&
    project.startDate > today
  );
}

export function meetingStart(entry: CalendarEntryListItem): Date | null {
  if (entry.isAllDay)
    return entry.startDate ? parseDayKey(entry.startDate) : null;
  return entry.startsAt ? new Date(entry.startsAt) : null;
}

/** When the meeting stops mattering to "upcoming": its end, or the end of its last day when all-day. */
function meetingEnd(entry: CalendarEntryListItem): Date | null {
  if (entry.isAllDay) {
    const last = entry.endDate ?? entry.startDate;
    if (!last) return null;
    const end = parseDayKey(last);
    end.setDate(end.getDate() + 1);
    return end;
  }
  const value = entry.endsAt ?? entry.startsAt;
  return value ? new Date(value) : null;
}

export function selectUpcomingMeetings(
  entries: CalendarEntryListItem[],
  now: Date,
  limit?: number,
): CalendarEntryListItem[] {
  const upcoming = entries
    .filter(
      (entry) =>
        entry.status === "Scheduled" && MEETING_TYPES.includes(entry.entryType),
    )
    .filter((entry) => {
      const end = meetingEnd(entry);
      return end !== null && end.getTime() >= now.getTime();
    })
    .sort(
      (a, b) =>
        (meetingStart(a)?.getTime() ?? Infinity) -
        (meetingStart(b)?.getTime() ?? Infinity),
    );
  return limit === undefined ? upcoming : upcoming.slice(0, limit);
}

/** Month + day of a meeting as seen in its own time zone, so a late-evening meeting stays on its day. */
export function meetingDayParts(
  entry: CalendarEntryListItem,
): { month: string; day: string } | null {
  const start = meetingStart(entry);
  if (!start) return null;
  const zone = entry.isAllDay ? undefined : (entry.timeZoneId ?? undefined);
  const parts = (timeZone?: string) =>
    new Intl.DateTimeFormat("en-US", {
      month: "short",
      day: "2-digit",
      ...(timeZone ? { timeZone } : {}),
    }).formatToParts(start);
  let formatted: Intl.DateTimeFormatPart[];
  try {
    formatted = parts(zone);
  } catch {
    formatted = parts();
  }
  const get = (type: string) =>
    formatted.find((part) => part.type === type)?.value ?? "";
  return { month: get("month").toUpperCase(), day: get("day") };
}

const countLabel = (count: number, truncated: boolean) =>
  `${count}${truncated ? "+" : ""}`;

export interface DashboardMetricSources {
  /** null when the source could not be loaded. */
  tasks: CollectedList<TaskDetail> | null;
  projects: CollectedList<CalendarEntryListItem> | null;
}

export function buildMetrics(
  { tasks, projects }: DashboardMetricSources,
  now: Date,
): DashboardMetric[] {
  const today = localDayKey(now);
  const unavailable = { value: "–", delta: "Unavailable" };

  const projectMetric = projects
    ? {
        value: countLabel(
          projects.items.filter((p) => isActiveProject(p, today)).length,
          projects.truncated,
        ),
        delta: `${projects.items.filter((p) => isUpcomingProject(p, today)).length} upcoming`,
      }
    : unavailable;

  let pendingMetric = unavailable;
  let completedMetric = unavailable;
  let overdueMetric = unavailable;
  if (tasks) {
    const open = tasks.items.filter(isOpenTask);
    const dueToday = open.filter(
      (task) => localDayKey(new Date(task.deadlineAt)) === today,
    ).length;
    const completed = tasks.items.filter(
      (task) => task.workflowStatus === "Completed",
    );
    const monthKey = today.slice(0, 7);
    const completedThisMonth = completed.filter((task) =>
      task.assignments.some(
        (assignment) =>
          assignment.completedAt &&
          localDayKey(new Date(assignment.completedAt)).startsWith(monthKey),
      ),
    ).length;
    const overdue = open.filter(
      (task) => task.timelineStatus === "Overdue",
    ).length;

    pendingMetric = {
      value: countLabel(open.length, tasks.truncated),
      delta: `${dueToday} due today`,
    };
    completedMetric = {
      value: countLabel(completed.length, tasks.truncated),
      delta: `${completedThisMonth} this month`,
    };
    overdueMetric = {
      value: countLabel(overdue, tasks.truncated),
      delta: `of ${open.length} open`,
    };
  }

  return [
    { label: "Active projects", icon: "projects", ...projectMetric },
    { label: "Pending tasks", icon: "pending", ...pendingMetric },
    { label: "Completed tasks", icon: "completed", ...completedMetric },
    { label: "Overdue tasks", icon: "overdue", ...overdueMetric },
  ];
}
