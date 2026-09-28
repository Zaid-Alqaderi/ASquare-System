import assert from "node:assert/strict";
import { test } from "node:test";
import type { CalendarEntryListItem } from "../../../shared/lib/api/types/calendar.types";
import type {
  TaskAssignment,
  TaskDetail,
} from "../../../shared/lib/api/types/tasks.types";
import {
  DASHBOARD_MAX_PAGES,
  buildMetrics,
  collectPages,
  selectAttentionTasks,
  selectUpcomingMeetings,
} from "./dashboard-data.utils";

const IT = "10000000-0000-0000-0000-000000000001";
const NOW = new Date(2026, 8, 26, 12, 0, 0);

const assignment = (over: Partial<TaskAssignment> = {}): TaskAssignment => ({
  id: "a",
  assigneeEmployeeId: "e1",
  assigneeDepartmentIdSnapshot: IT,
  assignedByEmployeeId: "e0",
  status: "Accepted",
  assignedAt: "2026-09-01T00:00:00Z",
  acceptedAt: null,
  startedAt: null,
  completedAt: null,
  rejectedAt: null,
  rejectionReason: null,
  withdrawnAt: null,
  withdrawnByEmployeeId: null,
  replacementAssignmentId: null,
  rowVersion: "v",
  timelineStatus: "OnTrack",
  ...over,
});

const task = (id: string, over: Partial<TaskDetail> = {}): TaskDetail => ({
  id,
  title: id,
  description: null,
  priority: "Normal",
  deadlineAt: new Date(2026, 8, 30, 12).toISOString(),
  timeZoneId: "UTC",
  createdByEmployeeId: "e0",
  createdAt: "2026-09-01T00:00:00Z",
  updatedAt: "2026-09-01T00:00:00Z",
  cancelledAt: null,
  cancelledByEmployeeId: null,
  archivedAt: null,
  archivedByEmployeeId: null,
  rowVersion: "v",
  workflowStatus: "Accepted",
  timelineStatus: "OnTrack",
  assignments: [assignment()],
  projectId: null,
  columnId: null,
  position: null,
  ...over,
});

const entry = (
  id: string,
  over: Partial<CalendarEntryListItem> = {},
): CalendarEntryListItem => ({
  id,
  entryType: "DepartmentMeeting",
  title: id,
  projectScope: null,
  department: { id: IT, name: "IT Solutions" },
  clientNameSnapshot: null,
  isAllDay: false,
  startDate: null,
  endDate: null,
  startsAt: new Date(2026, 8, 27, 10).toISOString(),
  endsAt: new Date(2026, 8, 27, 11).toISOString(),
  timeZoneId: "UTC",
  locationType: "Online",
  status: "Scheduled",
  ...over,
});

const project = (
  id: string,
  startDate: string,
  endDate: string,
  departmentId: string | null = IT,
) =>
  entry(id, {
    entryType: "Project",
    isAllDay: true,
    startDate,
    endDate,
    startsAt: null,
    endsAt: null,
    timeZoneId: null,
    department: departmentId ? { id: departmentId, name: "d" } : null,
  });

test("collectPages stops once every row is read", async () => {
  const pages: number[] = [];
  const result = await collectPages(async (page) => {
    pages.push(page);
    return { items: page === 1 ? [1, 2] : [3], totalCount: 3 };
  }, DASHBOARD_MAX_PAGES);
  assert.deepEqual(result, { items: [1, 2, 3], truncated: false });
  assert.deepEqual(pages, [1, 2]);
});

test("collectPages reports truncation at the page cap", async () => {
  const result = await collectPages(async () => ({
    items: [1],
    totalCount: 1000,
  }), DASHBOARD_MAX_PAGES);
  assert.equal(result.truncated, true);
  assert.equal(result.items.length, DASHBOARD_MAX_PAGES);
});

test("attention tasks put overdue first, skip closed tasks and order by deadline", () => {
  const tasks = [
    task("later", { deadlineAt: "2026-10-05T00:00:00Z" }),
    task("soon", { deadlineAt: "2026-09-28T00:00:00Z" }),
    task("late", {
      timelineStatus: "Overdue",
      deadlineAt: "2026-09-10T00:00:00Z",
    }),
    task("done", { workflowStatus: "Completed" }),
    task("cancelled", {
      cancelledAt: "2026-09-02T00:00:00Z",
      workflowStatus: "Cancelled",
    }),
    task("archived", { archivedAt: "2026-09-02T00:00:00Z" }),
  ];
  assert.deepEqual(
    selectAttentionTasks(tasks, 10).map((t) => t.id),
    ["late", "soon", "later"],
  );
  assert.equal(selectAttentionTasks(tasks, 2).length, 2);
});

test("metrics count real tasks and projects, and flag unavailable sources", () => {
  const tasks = {
    truncated: false,
    items: [
      task("open-today", {
        deadlineAt: new Date(2026, 8, 26, 18).toISOString(),
      }),
      task("overdue", { timelineStatus: "Overdue" }),
      task("done", {
        workflowStatus: "Completed",
        assignments: [
          assignment({
            status: "Completed",
            completedAt: new Date(2026, 8, 3).toISOString(),
          }),
        ],
      }),
    ],
  };
  const projects = {
    truncated: false,
    items: [
      project("active", "2026-09-01", "2026-10-01"),
      project("upcoming", "2026-10-05", "2026-11-01"),
      project("finished", "2026-08-01", "2026-08-31"),
    ],
  };
  const byLabel = (metrics: ReturnType<typeof buildMetrics>) =>
    Object.fromEntries(
      metrics.map((m) => [m.label, `${m.value} | ${m.delta}`]),
    );

  assert.deepEqual(byLabel(buildMetrics({ tasks, projects }, NOW)), {
    "Active projects": "1 | 1 upcoming",
    "Pending tasks": "2 | 1 due today",
    "Completed tasks": "1 | 1 this month",
    "Overdue tasks": "1 | of 2 open",
  });

  const missing = byLabel(buildMetrics({ tasks: null, projects: null }, NOW));
  assert.equal(missing["Pending tasks"], "– | Unavailable");
  assert.equal(missing["Active projects"], "– | Unavailable");
});

test("upcoming meetings exclude projects, past and cancelled entries and sort by start", () => {
  const entries = [
    entry("later", {
      startsAt: new Date(2026, 9, 2, 9).toISOString(),
      endsAt: new Date(2026, 9, 2, 10).toISOString(),
    }),
    entry("sooner"),
    entry("past", {
      startsAt: new Date(2026, 8, 20, 9).toISOString(),
      endsAt: new Date(2026, 8, 20, 10).toISOString(),
    }),
    entry("cancelled", { status: "Cancelled" }),
    entry("event", { entryType: "EventDate" }),
    project("project", "2026-09-01", "2026-10-01"),
  ];
  assert.deepEqual(
    selectUpcomingMeetings(entries, NOW).map((e) => e.id),
    ["sooner", "later"],
  );
});
