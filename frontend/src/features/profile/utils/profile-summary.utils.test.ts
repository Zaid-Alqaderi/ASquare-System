import assert from "node:assert/strict";
import { test } from "node:test";
import type { CalendarEntryListItem } from "../../../shared/lib/api/types/calendar.types";
import type {
  TaskAssignment,
  TaskDetail,
} from "../../../shared/lib/api/types/tasks.types";
import { selectMyProjects, selectMyTasks } from "./profile-summary.utils";

const ME = "me";
const IT = "10000000-0000-0000-0000-000000000001";
const MARKETING = "10000000-0000-0000-0000-000000000002";

const assignment = (over: Partial<TaskAssignment> = {}): TaskAssignment => ({
  id: "a",
  assigneeEmployeeId: ME,
  assigneeDepartmentIdSnapshot: IT,
  assignedByEmployeeId: "boss",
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
  deadlineAt: "2026-10-01T00:00:00Z",
  timeZoneId: "UTC",
  createdByEmployeeId: "boss",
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

const project = (
  id: string,
  startDate: string,
  endDate: string,
  over: Partial<CalendarEntryListItem> = {},
): CalendarEntryListItem => ({
  id,
  entryType: "Project",
  title: id,
  projectScope: "Department",
  department: { id: IT, name: "IT" },
  clientNameSnapshot: null,
  isAllDay: true,
  startDate,
  endDate,
  startsAt: null,
  endsAt: null,
  timeZoneId: null,
  locationType: "Unspecified",
  status: "Scheduled",
  ...over,
});

test("my tasks: only ones where I hold a live assignment, overdue first", () => {
  const tasks = [
    task("later", { deadlineAt: "2026-11-01T00:00:00Z" }),
    task("soon", { deadlineAt: "2026-10-02T00:00:00Z" }),
    task("late", {
      timelineStatus: "Overdue",
      deadlineAt: "2026-09-10T00:00:00Z",
    }),
    task("someone-else", {
      assignments: [assignment({ assigneeEmployeeId: "other" })],
    }),
    task("i-withdrew", { assignments: [assignment({ status: "Withdrawn" })] }),
    task("done", { workflowStatus: "Completed" }),
    task("cancelled", {
      cancelledAt: "2026-09-02T00:00:00Z",
      workflowStatus: "Cancelled",
    }),
    task("archived", { archivedAt: "2026-09-02T00:00:00Z" }),
  ];
  assert.deepEqual(
    selectMyTasks(tasks, ME).map((t) => t.id),
    ["late", "soon", "later"],
  );
});

test("my projects: company-wide plus my department, unfinished only, running first", () => {
  const today = "2026-09-26";
  const projects = [
    project("upcoming-it", "2026-10-10", "2026-11-01"),
    project("running-it", "2026-09-01", "2026-12-01"),
    project("running-soon-end", "2026-09-01", "2026-10-01"),
    project("company", "2026-09-05", "2026-11-30", {
      projectScope: "CompanyWide",
      department: null,
    }),
    project("marketing", "2026-09-01", "2026-12-01", {
      department: { id: MARKETING, name: "Marketing" },
    }),
    project("finished", "2026-08-01", "2026-09-25"),
    project("cancelled", "2026-09-01", "2026-12-01", { status: "Cancelled" }),
  ];
  assert.deepEqual(
    selectMyProjects(projects, IT, today).map((p) => p.id),
    ["running-soon-end", "company", "running-it", "upcoming-it"],
  );
  assert.deepEqual(
    selectMyProjects(projects, null, today).map((p) => p.id),
    ["company"],
  );
});
