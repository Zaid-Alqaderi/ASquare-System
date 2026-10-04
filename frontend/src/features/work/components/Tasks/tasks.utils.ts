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

/** Assignments that still count toward the task (withdrawn / replaced ones are history). */
export const liveAssignments = (task: TaskDetail) =>
  task.assignments.filter(
    (a) => a.status !== "Withdrawn" && a.status !== "Replaced",
  );

/** Dot colour for a workflow status, used where a full badge would be noise. */
export const workflowDot: Record<TaskWorkflowStatus, string> = {
  PendingAcceptance: "bg-asquare-warning",
  Accepted: "bg-asquare-accent",
  InProgress: "bg-asquare-primary",
  Completed: "bg-asquare-success",
  Rejected: "bg-asquare-destructive",
  Cancelled: "bg-subtle",
};

export type TaskGroupKey = "pending" | "active" | "completed" | "closed";

export const TASK_GROUPS: { key: TaskGroupKey; title: string; hint: string }[] =
  [
    {
      key: "pending",
      title: "Waiting for a response",
      hint: "Not accepted yet",
    },
    {
      key: "active",
      title: "In progress",
      hint: "Accepted or being worked on",
    },
    { key: "completed", title: "Completed", hint: "Finished tasks" },
    { key: "closed", title: "Closed", hint: "Rejected, cancelled or archived" },
  ];

export function groupOf(task: TaskDetail): TaskGroupKey {
  if (task.archivedAt) return "closed";
  switch (task.workflowStatus) {
    case "PendingAcceptance":
      return "pending";
    case "Accepted":
    case "InProgress":
      return "active";
    case "Completed":
      return "completed";
    default:
      return "closed";
  }
}

const relative = new Intl.RelativeTimeFormat("en", { numeric: "auto" });

function relativeFromNow(target: Date) {
  const diffMs = target.getTime() - Date.now();
  const minutes = Math.round(diffMs / 60_000);
  if (Math.abs(minutes) < 60) return relative.format(minutes, "minute");
  const hours = Math.round(minutes / 60);
  if (Math.abs(hours) < 24) return relative.format(hours, "hour");
  return relative.format(Math.round(hours / 24), "day");
}

/** One human line about the deadline; `urgent` is true when the task is overdue. */
export function deadlineSummary(task: TaskDetail): {
  text: string;
  urgent: boolean;
} {
  if (task.timelineStatus === "CompletedOnTime")
    return { text: "Completed on time", urgent: false };
  if (task.timelineStatus === "CompletedLate")
    return { text: "Completed late", urgent: false };
  const due = new Date(task.deadlineAt);
  if (Number.isNaN(due.getTime())) return { text: "-", urgent: false };
  const when = relativeFromNow(due);
  return task.timelineStatus === "Overdue"
    ? { text: `Overdue - was due ${when}`, urgent: true }
    : { text: `Due ${when}`, urgent: false };
}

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
    assignment.status === "Withdrawn" || assignment.status === "Replaced"
      ? 1
      : 0;
  return [...assignments].sort(
    (a, b) => rank(a) - rank(b) || a.assignedAt.localeCompare(b.assignedAt),
  );
}
