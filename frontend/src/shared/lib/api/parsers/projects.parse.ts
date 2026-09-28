import {
  requireArray,
  requireBoolean,
  requireGuid,
  requireNullableGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import { PROJECT_MEMBER_ROLES, PROJECT_STATUSES } from "../types/projects.types";
import type {
  ProjectActivityItem,
  ProjectBoard,
  ProjectBoardColumnSummary,
  ProjectChatLink,
  ProjectDocListResult,
  ProjectDocSummary,
  ProjectFileListResult,
  ProjectFileSummary,
  ProjectListResult,
  ProjectMemberListResult,
  ProjectMemberSummary,
  ProjectOverview,
  ProjectPersonRef,
  ProjectSummary,
} from "../types/projects.types";
import { parseNullable, requireObject, requireOneOf } from "./parse.helpers";

function parsePersonRef(value: unknown, field: string): ProjectPersonRef {
  const record = requireObject(value, field);
  return {
    employeeId: requireGuid(record.employeeId, `${field}.employeeId`),
    name: requireString(record.name, `${field}.name`),
    initials: requireNullableString(record.initials, `${field}.initials`),
  };
}

function parseNullablePersonRef(
  value: unknown,
  field: string,
): ProjectPersonRef | null {
  return parseNullable(value, (v) => parsePersonRef(v, field));
}

export function parseProjectSummary(value: unknown): ProjectSummary {
  const record = requireObject(value, "Project payload");
  return {
    id: requireGuid(record.id, "id"),
    name: requireString(record.name, "name"),
    description: requireNullableString(record.description, "description"),
    status: requireOneOf(record.status, PROJECT_STATUSES, "status"),
    owner: parsePersonRef(record.owner, "owner"),
    departmentId: requireNullableGuid(record.departmentId, "departmentId"),
    createdBy: parsePersonRef(record.createdBy, "createdBy"),
    startDate: requireNullableString(record.startDate, "startDate"),
    endDate: requireNullableString(record.endDate, "endDate"),
    createdAt: requireString(record.createdAt, "createdAt"),
    archivedAt: requireNullableString(record.archivedAt, "archivedAt"),
    rowVersion: requireGuid(record.rowVersion, "rowVersion"),
  };
}

export function parseProjectListResult(payload: unknown): ProjectListResult {
  const record = requireObject(payload, "Project list payload");
  return {
    items: requireArray(record.items, "items").map(parseProjectSummary),
    page: requireNumber(record.page, "page"),
    pageSize: requireNumber(record.pageSize, "pageSize"),
    totalCount: requireNumber(record.totalCount, "totalCount"),
  };
}

export function parseProjectMemberSummary(
  value: unknown,
): ProjectMemberSummary {
  const record = requireObject(value, "Project member payload");
  return {
    employeeId: requireGuid(record.employeeId, "member.employeeId"),
    name: requireString(record.name, "member.name"),
    initials: requireNullableString(record.initials, "member.initials"),
    role: requireOneOf(record.role, PROJECT_MEMBER_ROLES, "member.role"),
  };
}

export function parseBoardColumnSummary(
  value: unknown,
): ProjectBoardColumnSummary {
  const record = requireObject(value, "Board column summary payload");
  return {
    id: requireGuid(record.id, "column.id"),
    name: requireString(record.name, "column.name"),
    order: requireNumber(record.order, "column.order"),
    taskCount: requireNumber(record.taskCount, "column.taskCount"),
    rowVersion: requireGuid(record.rowVersion, "column.rowVersion"),
  };
}

/** PATCH .../board/columns/reorder response: { columns: ProjectBoardColumnSummary[] }. */
export function parseBoardColumnSummaryList(
  payload: unknown,
): ProjectBoardColumnSummary[] {
  const record = requireObject(payload, "Board column list payload");
  return requireArray(record.columns, "columns").map(parseBoardColumnSummary);
}

function parseActivityItem(value: unknown): ProjectActivityItem {
  const record = requireObject(value, "Project activity payload");
  return {
    id: requireGuid(record.id, "activity.id"),
    kind: requireString(record.kind, "activity.kind"),
    summary: requireString(record.summary, "activity.summary"),
    actor: parseNullablePersonRef(record.actor, "activity.actor"),
    occurredAt: requireString(record.occurredAt, "activity.occurredAt"),
  };
}

export function parseProjectDocSummary(value: unknown): ProjectDocSummary {
  const record = requireObject(value, "Project doc payload");
  return {
    id: requireGuid(record.id, "doc.id"),
    title: requireString(record.title, "doc.title"),
    updatedAt: requireString(record.updatedAt, "doc.updatedAt"),
    updatedBy: parseNullablePersonRef(record.updatedBy, "doc.updatedBy"),
  };
}

export function parseProjectFileSummary(value: unknown): ProjectFileSummary {
  const record = requireObject(value, "Project file payload");
  return {
    id: requireGuid(record.id, "file.id"),
    displayName: requireString(record.displayName, "file.displayName"),
    updatedAt: requireString(record.updatedAt, "file.updatedAt"),
    uploadedBy: parseNullablePersonRef(record.uploadedBy, "file.uploadedBy"),
  };
}

export function parseProjectOverview(payload: unknown): ProjectOverview {
  const record = requireObject(payload, "Project overview payload");
  const currentMember = record.currentMember;
  return {
    project: parseProjectSummary(record.project),
    currentMember: parseNullable(currentMember, (value) => {
      const memberRecord = requireObject(value, "currentMember");
      return {
        role: requireOneOf(
          memberRecord.role,
          PROJECT_MEMBER_ROLES,
          "currentMember.role",
        ),
      };
    }),
    canManage: requireBoolean(record.canManage, "canManage"),
    members: requireArray(record.members, "members").map(
      parseProjectMemberSummary,
    ),
    boardColumns: requireArray(record.boardColumns, "boardColumns").map(
      parseBoardColumnSummary,
    ),
    recentActivity: requireArray(
      record.recentActivity,
      "recentActivity",
    ).map(parseActivityItem),
    recentDocs: requireArray(record.recentDocs, "recentDocs").map(
      parseProjectDocSummary,
    ),
    recentFiles: requireArray(record.recentFiles, "recentFiles").map(
      parseProjectFileSummary,
    ),
  };
}

/** GET .../board columns carry a real `tasks` array, not `taskCount` (unlike the overview/summary shape) - the
 * board tab fetches cards separately via api.tasks.list, so `tasks` here is only used to derive a count. */
function parseBoardColumnForBoard(value: unknown): ProjectBoardColumnSummary {
  const record = requireObject(value, "Board column payload");
  return {
    id: requireGuid(record.id, "column.id"),
    name: requireString(record.name, "column.name"),
    order: requireNumber(record.order, "column.order"),
    taskCount: requireArray(record.tasks, "column.tasks").length,
    rowVersion: requireGuid(record.rowVersion, "column.rowVersion"),
  };
}

export function parseProjectBoard(payload: unknown): ProjectBoard {
  const record = requireObject(payload, "Project board payload");
  return {
    columns: requireArray(record.columns, "columns").map(parseBoardColumnForBoard),
  };
}

export function parseProjectDocListResult(
  payload: unknown,
): ProjectDocListResult {
  const record = requireObject(payload, "Project doc list payload");
  return {
    items: requireArray(record.items, "items").map(parseProjectDocSummary),
  };
}

export function parseProjectFileListResult(
  payload: unknown,
): ProjectFileListResult {
  const record = requireObject(payload, "Project file list payload");
  return {
    items: requireArray(record.items, "items").map(parseProjectFileSummary),
  };
}

export function parseProjectMemberListResult(
  payload: unknown,
): ProjectMemberListResult {
  const record = requireObject(payload, "Project member list payload");
  return {
    items: requireArray(record.items, "items").map(parseProjectMemberSummary),
  };
}

export function parseProjectChatLink(payload: unknown): ProjectChatLink {
  const record = requireObject(payload, "Project chat link payload");
  return {
    conversationId: requireNullableGuid(
      record.conversationId,
      "conversationId",
    ),
  };
}
