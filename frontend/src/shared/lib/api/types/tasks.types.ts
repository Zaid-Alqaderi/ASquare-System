// Mirrors A.Square.InternalSystem.TaskManagement (TaskManagementContracts.cs).
// A task has its own rowVersion; every assignment has a separate rowVersion. Assignment routes take the
// ASSIGNMENT's rowVersion, task routes (update/cancel/archive/restore) take the TASK's.

export const TASK_PRIORITIES = ["Low", "Normal", "High", "Urgent"] as const;
export type TaskPriority = (typeof TASK_PRIORITIES)[number];

export const TASK_WORKFLOW_STATUSES = [
  "PendingAcceptance",
  "Accepted",
  "InProgress",
  "Completed",
  "Rejected",
  "Cancelled",
] as const;
export type TaskWorkflowStatus = (typeof TASK_WORKFLOW_STATUSES)[number];

export const TASK_ASSIGNMENT_STATUSES = [
  "PendingAcceptance",
  "Accepted",
  "InProgress",
  "Completed",
  "Rejected",
  "Withdrawn",
  "Replaced",
] as const;
export type TaskAssignmentStatus = (typeof TASK_ASSIGNMENT_STATUSES)[number];

export const TASK_TIMELINE_STATUSES = [
  "OnTrack",
  "Overdue",
  "CompletedOnTime",
  "CompletedLate",
] as const;
export type TaskTimelineStatus = (typeof TASK_TIMELINE_STATUSES)[number];

export interface TaskAssignment {
  id: string;
  assigneeEmployeeId: string;
  assigneeDepartmentIdSnapshot: string | null;
  assignedByEmployeeId: string;
  status: TaskAssignmentStatus;
  assignedAt: string;
  acceptedAt: string | null;
  startedAt: string | null;
  completedAt: string | null;
  rejectedAt: string | null;
  rejectionReason: string | null;
  withdrawnAt: string | null;
  withdrawnByEmployeeId: string | null;
  replacementAssignmentId: string | null;
  /** The assignment's own concurrency token, separate from the task's. */
  rowVersion: string;
  timelineStatus: TaskTimelineStatus;
}

export interface TaskDetail {
  id: string;
  title: string;
  description: string | null;
  priority: TaskPriority;
  deadlineAt: string;
  timeZoneId: string;
  createdByEmployeeId: string;
  createdAt: string;
  updatedAt: string;
  cancelledAt: string | null;
  cancelledByEmployeeId: string | null;
  archivedAt: string | null;
  archivedByEmployeeId: string | null;
  /** The task's own concurrency token. */
  rowVersion: string;
  workflowStatus: TaskWorkflowStatus;
  timelineStatus: TaskTimelineStatus;
  assignments: TaskAssignment[];
  /** Board placement (migration `AddProjectLinkToTasks`, D-041): null when the task is outside any project. */
  projectId: string | null;
  columnId: string | null;
  position: number | null;
}

export interface TaskListResult {
  items: TaskDetail[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface TaskListQuery {
  page?: number;
  pageSize?: number;
  includeArchived?: boolean;
  priority?: TaskPriority | null;
  timelineStatus?: TaskTimelineStatus | null;
  assignmentStatus?: TaskAssignmentStatus | null;
  assigneeEmployeeId?: string | null;
  departmentId?: string | null;
  /** RFC 3339 instant */
  deadlineFrom?: string | null;
  /** RFC 3339 instant */
  deadlineTo?: string | null;
  /** Scopes to one project's board (D-041); the Projects board tab uses this instead of a separate tasks contract. */
  projectId?: string | null;
}

export interface TaskCreateInput {
  title: string;
  description?: string | null;
  priority: TaskPriority;
  /** RFC 3339 instant (`Z` or numeric offset) */
  deadlineAt: string;
  /** IANA zone id, e.g. "Asia/Amman" — "UTC" alone is rejected, use "Etc/UTC" */
  timeZoneId: string;
  assigneeEmployeeIds: string[];
  /** Optional board placement at creation (D-041): set together or not at all. */
  projectId?: string | null;
  columnId?: string | null;
  position?: number | null;
}

export interface TaskUpdateInput {
  rowVersion: string;
  title: string;
  description?: string | null;
  priority: TaskPriority;
  deadlineAt: string;
  timeZoneId: string;
}

/** Task-level cancel/archive/restore. `rowVersion` is the TASK's. */
export interface TaskLifecycleInput {
  rowVersion: string;
}

/** accept/start/complete. `rowVersion` is the ASSIGNMENT's. */
export interface TaskAssignmentActionInput {
  rowVersion: string;
}

export interface TaskAssignmentRejectInput {
  rowVersion: string;
  reason: string;
}

export interface TaskAssignmentReplaceInput {
  rowVersion: string;
  newAssigneeEmployeeId: string;
}
