import { API_PATHS } from "../api.config";
import {
  requestInternalEmpty,
  requestInternalJson,
  requestInternalJsonOrNotFound,
} from "../client/api.client";
import {
  parseBoardColumnSummary,
  parseBoardColumnSummaryList,
  parseProjectBoard,
  parseProjectChatLink,
  parseProjectDocListResult,
  parseProjectFileListResult,
  parseProjectListResult,
  parseProjectMemberListResult,
  parseProjectOverview,
  parseProjectSummary,
} from "../parsers/projects.parse";
import type {
  ProjectAddColumnInput,
  ProjectAddMemberInput,
  ProjectListQuery,
  ProjectCreateInput,
  ProjectMoveTaskInput,
  ProjectLifecycleInput,
  ProjectRenameColumnInput,
  ProjectReorderColumnsInput,
} from "../types/projects.types";

const jsonBody = (body: unknown) => JSON.stringify(body);

function buildProjectListPath(query: ProjectListQuery = {}) {
  const params = new URLSearchParams();
  if (query.page != null) params.set("page", String(query.page));
  if (query.pageSize != null) params.set("pageSize", String(query.pageSize));
  if (query.status) params.set("status", query.status);
  if (query.departmentId) params.set("departmentId", query.departmentId);
  if (query.includeArchived != null) {
    params.set("includeArchived", String(query.includeArchived));
  }
  const qs = params.toString();
  return qs ? `${API_PATHS.projects.list}?${qs}` : API_PATHS.projects.list;
}

export const projectsApi = {
  create: async (input: ProjectCreateInput, signal?: AbortSignal) =>
    parseProjectSummary(
      await requestInternalJson(API_PATHS.projects.list, {
        method: "POST",
        body: jsonBody(input),
        signal,
      }),
    ),

  list: async (query: ProjectListQuery = {}, signal?: AbortSignal) =>
    parseProjectListResult(
      await requestInternalJson(buildProjectListPath(query), { signal }),
    ),

  /** null when the project does not exist or is not visible to the caller (404). */
  overview: async (projectId: string, signal?: AbortSignal) => {
    const payload = await requestInternalJsonOrNotFound(
      API_PATHS.projects.overview(projectId),
      { signal },
    );
    return payload === null ? null : parseProjectOverview(payload);
  },

  board: async (projectId: string, signal?: AbortSignal) =>
    parseProjectBoard(
      await requestInternalJson(API_PATHS.projects.board(projectId), {
        signal,
      }),
    ),

  /** Fractional position is computed client-side (midpoint of the neighbours in the target column). */
  moveCard: (taskId: string, input: ProjectMoveTaskInput, signal?: AbortSignal) =>
    requestInternalEmpty(API_PATHS.projects.moveCard(taskId), {
      method: "PATCH",
      body: jsonBody(input),
      signal,
    }),

  addColumn: async (projectId: string, input: ProjectAddColumnInput, signal?: AbortSignal) =>
    parseBoardColumnSummary(
      await requestInternalJson(API_PATHS.projects.addColumn(projectId), {
        method: "POST",
        body: jsonBody(input),
        signal,
      }),
    ),

  /** The response carries the column's freshly-rotated rowVersion - never reuse the value that was sent. */
  renameColumn: async (
    projectId: string,
    columnId: string,
    input: ProjectRenameColumnInput,
    signal?: AbortSignal,
  ) =>
    parseBoardColumnSummary(
      await requestInternalJson(API_PATHS.projects.renameColumn(projectId, columnId), {
        method: "PATCH",
        body: jsonBody(input),
        signal,
      }),
    ),

  reorderColumns: async (
    projectId: string,
    input: ProjectReorderColumnsInput,
    signal?: AbortSignal,
  ) =>
    parseBoardColumnSummaryList(
      await requestInternalJson(API_PATHS.projects.reorderColumns(projectId), {
        method: "PATCH",
        body: jsonBody(input),
        signal,
      }),
    ),

  /** Soft delete (removed_at), same convention as removeMember. Fails 422 if the column still has active tasks
   * or is the board's last remaining column. */
  deleteColumn: (projectId: string, columnId: string, signal?: AbortSignal) =>
    requestInternalEmpty(API_PATHS.projects.deleteColumn(projectId, columnId), {
      method: "DELETE",
      signal,
    }),

  docs: async (projectId: string, signal?: AbortSignal) =>
    parseProjectDocListResult(
      await requestInternalJson(API_PATHS.projects.docs(projectId), {
        signal,
      }),
    ),

  files: async (projectId: string, signal?: AbortSignal) =>
    parseProjectFileListResult(
      await requestInternalJson(API_PATHS.projects.files(projectId), {
        signal,
      }),
    ),

  members: async (projectId: string, signal?: AbortSignal) =>
    parseProjectMemberListResult(
      await requestInternalJson(API_PATHS.projects.members(projectId), {
        signal,
      }),
    ),

  addMember: (projectId: string, input: ProjectAddMemberInput, signal?: AbortSignal) =>
    requestInternalEmpty(API_PATHS.projects.members(projectId), {
      method: "POST",
      body: jsonBody(input),
      signal,
    }),

  /** Soft delete (D-040): sets removed_at, never a hard delete. */
  removeMember: (projectId: string, employeeId: string, signal?: AbortSignal) =>
    requestInternalEmpty(API_PATHS.projects.removeMember(projectId, employeeId), {
      method: "DELETE",
      signal,
    }),

  chat: async (projectId: string, signal?: AbortSignal) =>
    parseProjectChatLink(
      await requestInternalJson(API_PATHS.projects.chat(projectId), {
        signal,
      }),
    ),

  rename: (projectId: string, name: string, rowVersion: string, signal?: AbortSignal) =>
    requestInternalEmpty(API_PATHS.projects.rename(projectId), {
      method: "PATCH",
      body: jsonBody({ name, rowVersion }),
      signal,
    }),

  cancel: (projectId: string, input: ProjectLifecycleInput, signal?: AbortSignal) =>
    requestInternalEmpty(API_PATHS.projects.cancel(projectId), {
      method: "POST",
      body: jsonBody(input),
      signal,
    }),

  archive: (projectId: string, input: ProjectLifecycleInput, signal?: AbortSignal) =>
    requestInternalEmpty(API_PATHS.projects.archive(projectId), {
      method: "POST",
      body: jsonBody(input),
      signal,
    }),

  restore: (projectId: string, input: ProjectLifecycleInput, signal?: AbortSignal) =>
    requestInternalEmpty(API_PATHS.projects.restore(projectId), {
      method: "POST",
      body: jsonBody(input),
      signal,
    }),
} as const;
