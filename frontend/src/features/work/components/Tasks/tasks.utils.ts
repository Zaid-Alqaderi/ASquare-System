import type {
  TaskAssignment,
  TaskAssignmentStatus,
  TaskDetail,
  TaskPriority,
  TaskTimelineStatus,
  TaskWorkflowStatus,
} from "@/shared/lib/api";

type Tone = "slate" | "teal" | "amber" | "red" | "violet" | "green";

// Three separate vocabularies on the wire: the task's workflowStatus, its timelineStatus, and each assignment's own
// status. They are shown separately and never merged into one "status".
export const workflowTone: Record<TaskWorkflowStatus, Tone> = {
  PendingAcceptance: "amber",
  Accepted: "violet",
  InProgress: "teal",
  Completed: "green",
  Rejected: "red",
  Cancelled: "slate",
};

export const assignmentTone: Record<TaskAssignmentStatus, Tone> = {
  PendingAcceptance: "amber",
  Accepted: "violet",
  InProgress: "teal",
  Completed: "green",
  Rejected: "red",
  Withdrawn: "slate",
  Replaced: "slate",
};

export const timelineTone: Record<TaskTimelineStatus, Tone> = {
  OnTrack: "teal",
  Overdue: "red",
  CompletedOnTime: "green",
  CompletedLate: "amber",
};

export const priorityTone: Record<TaskPriority, Tone> = {
  Low: "slate",
  Normal: "teal",
  High: "amber",
  Urgent: "red",
};

/** Statuses from which an assignment can no longer move (TaskAssignmentStatuses.Terminal). */
const TERMINAL_ASSIGNMENT: readonly TaskAssignmentStatus[] = [
  "Completed",
  "Withdrawn",
  "Replaced",
];

export const isAssignmentTerminal = (assignment: TaskAssignment) =>
  TERMINAL_ASSIGNMENT.includes(assignment.status);

export const isTaskClosed = (task: TaskDetail) =>
  task.cancelledAt !== null || task.archivedAt !== null;

/** Only cancelled or completed tasks can be archived (TaskItem.Archive). */
export const canArchiveTask = (task: TaskDetail) =>
  task.archivedAt === null &&
  (task.workflowStatus === "Cancelled" || task.workflowStatus === "Completed");

/** Assignments still in play, shown first; withdrawn/replaced history follows. */
export function sortAssignments(assignments: TaskAssignment[]) {
  const rank = (assignment: TaskAssignment) =>
    assignment.status === "Withdrawn" || assignment.status === "Replaced" ? 1 : 0;
  return [...assignments].sort(
    (a, b) => rank(a) - rank(b) || a.assignedAt.localeCompare(b.assignedAt),
  );
}
