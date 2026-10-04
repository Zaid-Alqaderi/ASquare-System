import {
  requireArray,
  requireGuid,
  requireNullableGuid,
  requireNullableNumber,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import {
  TASK_ASSIGNMENT_STATUSES,
  TASK_PRIORITIES,
  TASK_TIMELINE_STATUSES,
  TASK_WORKFLOW_STATUSES,
} from "../types/tasks.types";
import type {
  TaskAssignment,
  TaskDetail,
  TaskListResult,
} from "../types/tasks.types";
import { requireObject, requireOneOf } from "./parse.helpers";

export function parseTaskAssignment(value: unknown): TaskAssignment {
  const record = requireObject(value, "Task assignment");
  return {
    id: requireGuid(record.id, "assignment.id"),
    assigneeEmployeeId: requireGuid(
      record.assigneeEmployeeId,
      "assignment.assigneeEmployeeId",
    ),
    assigneeDepartmentIdSnapshot: requireNullableGuid(
      record.assigneeDepartmentIdSnapshot,
      "assignment.assigneeDepartmentIdSnapshot",
    ),
    assignedByEmployeeId: requireGuid(
      record.assignedByEmployeeId,
      "assignment.assignedByEmployeeId",
    ),
    status: requireOneOf(
      record.status,
      TASK_ASSIGNMENT_STATUSES,
      "assignment.status",
    ),
    assignedAt: requireString(record.assignedAt, "assignment.assignedAt"),
    acceptedAt: requireNullableString(
      record.acceptedAt,
      "assignment.acceptedAt",
    ),
    startedAt: requireNullableString(record.startedAt, "assignment.startedAt"),
    completedAt: requireNullableString(
      record.completedAt,
      "assignment.completedAt",
    ),
    rejectedAt: requireNullableString(
      record.rejectedAt,
      "assignment.rejectedAt",
    ),
    rejectionReason: requireNullableString(
      record.rejectionReason,
      "assignment.rejectionReason",
    ),
    withdrawnAt: requireNullableString(
      record.withdrawnAt,
      "assignment.withdrawnAt",
    ),
    withdrawnByEmployeeId: requireNullableGuid(
      record.withdrawnByEmployeeId,
      "assignment.withdrawnByEmployeeId",
    ),
    replacementAssignmentId: requireNullableGuid(
      record.replacementAssignmentId,
      "assignment.replacementAssignmentId",
    ),
    rowVersion: requireGuid(record.rowVersion, "assignment.rowVersion"),
    timelineStatus: requireOneOf(
      record.timelineStatus,
      TASK_TIMELINE_STATUSES,
      "assignment.timelineStatus",
    ),
  };
}

export function parseTaskDetail(payload: unknown): TaskDetail {
  const record = requireObject(payload, "Task payload");
  return {
    id: requireGuid(record.id, "id"),
    title: requireString(record.title, "title"),
    description: requireNullableString(record.description, "description"),
    priority: requireOneOf(record.priority, TASK_PRIORITIES, "priority"),
    deadlineAt: requireString(record.deadlineAt, "deadlineAt"),
    timeZoneId: requireString(record.timeZoneId, "timeZoneId"),
    createdByEmployeeId: requireGuid(
      record.createdByEmployeeId,
      "createdByEmployeeId",
    ),
    createdAt: requireString(record.createdAt, "createdAt"),
    updatedAt: requireString(record.updatedAt, "updatedAt"),
    cancelledAt: requireNullableString(record.cancelledAt, "cancelledAt"),
    cancelledByEmployeeId: requireNullableGuid(
      record.cancelledByEmployeeId,
      "cancelledByEmployeeId",
    ),
    archivedAt: requireNullableString(record.archivedAt, "archivedAt"),
    archivedByEmployeeId: requireNullableGuid(
      record.archivedByEmployeeId,
      "archivedByEmployeeId",
    ),
    rowVersion: requireGuid(record.rowVersion, "rowVersion"),
    workflowStatus: requireOneOf(
      record.workflowStatus,
      TASK_WORKFLOW_STATUSES,
      "workflowStatus",
    ),
    timelineStatus: requireOneOf(
      record.timelineStatus,
      TASK_TIMELINE_STATUSES,
      "timelineStatus",
    ),
    assignments: requireArray(record.assignments, "assignments").map(
      parseTaskAssignment,
    ),
    projectId: requireNullableGuid(record.projectId, "projectId"),
    columnId: requireNullableGuid(record.columnId, "columnId"),
    position: requireNullableNumber(record.position, "position"),
  };
}

export function parseTaskListResult(payload: unknown): TaskListResult {
  const record = requireObject(payload, "Task list payload");
  return {
    items: requireArray(record.items, "items").map(parseTaskDetail),
    page: requireNumber(record.page, "page"),
    pageSize: requireNumber(record.pageSize, "pageSize"),
    totalCount: requireNumber(record.totalCount, "totalCount"),
  };
}
