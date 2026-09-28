import { API_PATHS } from "../api.config";
import {
  requestInternalJson,
  requestInternalJsonOrNotFound,
} from "../client/api.client";
import { newOperationId } from "../operation-id";
import { parseTaskDetail, parseTaskListResult } from "../parsers/tasks.parse";
import type {
  TaskAssignmentActionInput,
  TaskAssignmentRejectInput,
  TaskAssignmentReplaceInput,
  TaskCreateInput,
  TaskLifecycleInput,
  TaskListQuery,
  TaskUpdateInput,
} from "../types/tasks.types";

function buildTaskListPath(query: TaskListQuery = {}) {
  const params = new URLSearchParams();
  if (query.page != null) params.set("page", String(query.page));
  if (query.pageSize != null) params.set("pageSize", String(query.pageSize));
  if (query.includeArchived != null) {
    params.set("includeArchived", String(query.includeArchived));
  }
  if (query.priority) params.set("priority", query.priority);
  if (query.timelineStatus) params.set("timelineStatus", query.timelineStatus);
  if (query.assignmentStatus)
    params.set("assignmentStatus", query.assignmentStatus);
  if (query.assigneeEmployeeId) {
    params.set("assigneeEmployeeId", query.assigneeEmployeeId);
  }
  if (query.departmentId) params.set("departmentId", query.departmentId);
  if (query.deadlineFrom) params.set("deadlineFrom", query.deadlineFrom);
  if (query.deadlineTo) params.set("deadlineTo", query.deadlineTo);
  if (query.projectId) params.set("projectId", query.projectId);

  const qs = params.toString();
  return qs ? `${API_PATHS.tasks.list}?${qs}` : API_PATHS.tasks.list;
}

const jsonBody = (body: unknown) => JSON.stringify(body);

/**
 * Every assignment-lifecycle route REQUIRES `X-Operation-Id` (single non-empty UUID; 400 otherwise). A new id is
 * generated for each call here, so callers cannot forget it and no two operations share one. (The API client's
 * one-shot 401 retry re-sends the same request, id included, which is the intended idempotent replay.)
 */
const operationHeaders = () => ({ "X-Operation-Id": newOperationId() });

type AssignmentPath = (taskId: string, assignmentId: string) => string;

async function postAssignmentAction(
  path: AssignmentPath,
  taskId: string,
  assignmentId: string,
  body: unknown,
  signal?: AbortSignal,
) {
  return parseTaskDetail(
    await requestInternalJson(path(taskId, assignmentId), {
      method: "POST",
      headers: operationHeaders(),
      body: jsonBody(body),
      signal,
    }),
  );
}

async function postTaskLifecycle(
  path: string,
  input: TaskLifecycleInput,
  signal?: AbortSignal,
) {
  return parseTaskDetail(
    await requestInternalJson(path, {
      method: "POST",
      body: jsonBody({ rowVersion: input.rowVersion }),
      signal,
    }),
  );
}

export const tasksApi = {
  list: async (query: TaskListQuery = {}, signal?: AbortSignal) =>
    parseTaskListResult(
      await requestInternalJson(buildTaskListPath(query), { signal }),
    ),

  /** null when the task does not exist or is not visible to the caller (404). */
  byId: async (taskId: string, signal?: AbortSignal) => {
    const payload = await requestInternalJsonOrNotFound(
      API_PATHS.tasks.byId(taskId),
      { signal },
    );
    return payload === null ? null : parseTaskDetail(payload);
  },

  create: async (input: TaskCreateInput, signal?: AbortSignal) =>
    parseTaskDetail(
      await requestInternalJson(API_PATHS.tasks.create, {
        method: "POST",
        body: jsonBody({
          title: input.title.trim(),
          ...(input.description?.trim()
            ? { description: input.description.trim() }
            : {}),
          priority: input.priority,
          deadlineAt: input.deadlineAt,
          timeZoneId: input.timeZoneId,
          assigneeEmployeeIds: input.assigneeEmployeeIds,
          ...(input.projectId ? { projectId: input.projectId, columnId: input.columnId } : {}),
          ...(input.position != null ? { position: input.position } : {}),
        }),
        signal,
      }),
    ),

  /** Uses the TASK's rowVersion. The whole editable set is required (title, priority, deadlineAt, timeZoneId). */
  update: async (
    taskId: string,
    input: TaskUpdateInput,
    signal?: AbortSignal,
  ) =>
    parseTaskDetail(
      await requestInternalJson(API_PATHS.tasks.byId(taskId), {
        method: "PATCH",
        body: jsonBody({
          rowVersion: input.rowVersion,
          title: input.title.trim(),
          description: input.description?.trim() || null,
          priority: input.priority,
          deadlineAt: input.deadlineAt,
          timeZoneId: input.timeZoneId,
        }),
        signal,
      }),
    ),

  // Task-level lifecycle: TASK rowVersion, no X-Operation-Id.
  cancel: (taskId: string, input: TaskLifecycleInput, signal?: AbortSignal) =>
    postTaskLifecycle(API_PATHS.tasks.cancel(taskId), input, signal),
  archive: (taskId: string, input: TaskLifecycleInput, signal?: AbortSignal) =>
    postTaskLifecycle(API_PATHS.tasks.archive(taskId), input, signal),
  restore: (taskId: string, input: TaskLifecycleInput, signal?: AbortSignal) =>
    postTaskLifecycle(API_PATHS.tasks.restore(taskId), input, signal),

  // Assignment lifecycle: ASSIGNMENT rowVersion + required X-Operation-Id.
  assignments: {
    accept: (
      taskId: string,
      assignmentId: string,
      input: TaskAssignmentActionInput,
      signal?: AbortSignal,
    ) =>
      postAssignmentAction(
        API_PATHS.tasks.acceptAssignment,
        taskId,
        assignmentId,
        { rowVersion: input.rowVersion },
        signal,
      ),
    reject: (
      taskId: string,
      assignmentId: string,
      input: TaskAssignmentRejectInput,
      signal?: AbortSignal,
    ) =>
      postAssignmentAction(
        API_PATHS.tasks.rejectAssignment,
        taskId,
        assignmentId,
        { rowVersion: input.rowVersion, reason: input.reason.trim() },
        signal,
      ),
    start: (
      taskId: string,
      assignmentId: string,
      input: TaskAssignmentActionInput,
      signal?: AbortSignal,
    ) =>
      postAssignmentAction(
        API_PATHS.tasks.startAssignment,
        taskId,
        assignmentId,
        { rowVersion: input.rowVersion },
        signal,
      ),
    complete: (
      taskId: string,
      assignmentId: string,
      input: TaskAssignmentActionInput,
      signal?: AbortSignal,
    ) =>
      postAssignmentAction(
        API_PATHS.tasks.completeAssignment,
        taskId,
        assignmentId,
        { rowVersion: input.rowVersion },
        signal,
      ),
    /** rowVersion only: the backend rejects any other property (a `reason` is accepted by reject, not withdraw). */
    withdraw: (
      taskId: string,
      assignmentId: string,
      input: TaskAssignmentActionInput,
      signal?: AbortSignal,
    ) =>
      postAssignmentAction(
        API_PATHS.tasks.withdrawAssignment,
        taskId,
        assignmentId,
        { rowVersion: input.rowVersion },
        signal,
      ),
    replace: (
      taskId: string,
      assignmentId: string,
      input: TaskAssignmentReplaceInput,
      signal?: AbortSignal,
    ) =>
      postAssignmentAction(
        API_PATHS.tasks.replaceAssignment,
        taskId,
        assignmentId,
        {
          rowVersion: input.rowVersion,
          newAssigneeEmployeeId: input.newAssigneeEmployeeId,
        },
        signal,
      ),
  },
} as const;
