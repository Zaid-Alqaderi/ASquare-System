// Provisional contract for A.Square.InternalSystem.Projects. The backend schema is implemented (migrations
// AddProjects, AddProjectLinkTo*, HardenProjectsSchema; see docs/internal-system/decisions/D-040-PROJECTS-MODULE.md)
// but there is no Application/Api layer yet, so every path here is a documented target, not a live endpoint. Shapes
// are designed to satisfy "one GET per tab, no per-card fetches" rather than mirroring an existing controller.

export const PROJECT_STATUSES = [
  "Planning",
  "Active",
  "OnHold",
  "Completed",
  "Cancelled",
] as const;
export type ProjectStatus = (typeof PROJECT_STATUSES)[number];

export const PROJECT_MEMBER_ROLES = ["Manager", "Member", "Viewer"] as const;
export type ProjectMemberRole = (typeof PROJECT_MEMBER_ROLES)[number];

/** A person reference embedded inline so a card never needs a second fetch to render a name or avatar. */
export interface ProjectPersonRef {
  employeeId: string;
  name: string;
  initials: string | null;
}

export interface ProjectSummary {
  id: string;
  name: string;
  description: string | null;
  status: ProjectStatus;
  owner: ProjectPersonRef;
  /** Optional owning department (`departments.id`); null for a company-wide project. */
  departmentId: string | null;
  createdBy: ProjectPersonRef;
  startDate: string | null;
  endDate: string | null;
  createdAt: string;
  /** Soft-archive timestamp (migration `AddProjectOwnershipAndArchiving`), D-041. */
  archivedAt: string | null;
  rowVersion: string;
}

/** GET /api/v1/projects */
export interface ProjectListQuery {
  page?: number;
  pageSize?: number;
  status?: ProjectStatus | null;
  departmentId?: string | null;
  includeArchived?: boolean;
}

export interface ProjectCreateInput {
  name: string;
  description: string | null;
  ownerEmployeeId: string;
  departmentId: string | null;
  startDate: string | null;
  endDate: string | null;
}

export interface ProjectLifecycleInput {
  rowVersion: string;
}

export interface ProjectListResult {
  items: ProjectSummary[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface ProjectMemberSummary {
  employeeId: string;
  name: string;
  initials: string | null;
  role: ProjectMemberRole;
}

export interface ProjectBoardColumnSummary {
  id: string;
  name: string;
  order: number;
  taskCount: number;
  rowVersion: string;
}

/** POST /api/v1/projects/{id}/board/columns body. */
export interface ProjectAddColumnInput {
  name: string;
}

/** PATCH /api/v1/projects/{id}/board/columns/{columnId} body. */
export interface ProjectRenameColumnInput {
  name: string;
  rowVersion: string;
}

/** PATCH /api/v1/projects/{id}/board/columns/reorder body — the full new column order, front to back. */
export interface ProjectReorderColumnsInput {
  columnIds: string[];
}

/** POST /api/v1/projects/{id}/members body. */
export interface ProjectAddMemberInput {
  employeeId: string;
  role: ProjectMemberRole;
}

export interface ProjectActivityItem {
  id: string;
  /** e.g. "DocUpdated", "MemberAdded", "MemberRemoved", "TaskMoved" — SharedAudit's event kind for this project. */
  kind: string;
  summary: string;
  actor: ProjectPersonRef | null;
  occurredAt: string;
}

export interface ProjectDocSummary {
  id: string;
  title: string;
  updatedAt: string;
  updatedBy: ProjectPersonRef | null;
}

export interface ProjectFileSummary {
  id: string;
  displayName: string;
  updatedAt: string;
  uploadedBy: ProjectPersonRef | null;
}

/** GET /api/v1/projects/{id}/overview — everything the Overview tab renders, in one call. */
export interface ProjectOverview {
  project: ProjectSummary;
  /** The caller's own membership row, or null when they can see the project without being a member (e.g. CEO). */
  currentMember: { role: ProjectMemberRole } | null;
  /** Server-computed via the same ProjectsAuthorization.CanManage check the backend mutations enforce - do not
   * derive this from currentMember.role alone, since CEO/global Administration can manage without a membership
   * row (currentMember is null for them). */
  canManage: boolean;
  members: ProjectMemberSummary[];
  boardColumns: ProjectBoardColumnSummary[];
  recentActivity: ProjectActivityItem[];
  recentDocs: ProjectDocSummary[];
  recentFiles: ProjectFileSummary[];
}

/**
 * GET /api/v1/projects/{id}/board — column metadata only (D-041). The cards themselves are real
 * `TaskManagement.Tasks` rows, read through `api.tasks.list({ projectId })` (`shared/lib/api/types/tasks.types.ts`),
 * not a project-local copy: a board task is the same `TaskDetail` the global Tasks feature uses.
 */
export interface ProjectBoard {
  columns: ProjectBoardColumnSummary[];
}

export interface ProjectMoveTaskInput {
  columnId: string;
  position: number;
}

/** GET /api/v1/projects/{id}/docs */
export interface ProjectDocListResult {
  items: ProjectDocSummary[];
}

/** GET /api/v1/projects/{id}/files */
export interface ProjectFileListResult {
  items: ProjectFileSummary[];
}

/** GET /api/v1/projects/{id}/members — active members only; removed rows are filtered by the backend's query filter. */
export interface ProjectMemberListResult {
  items: ProjectMemberSummary[];
}

/** GET /api/v1/projects/{id}/chat — the at-most-one Group conversation linked by chat_conversations.project_id. */
export interface ProjectChatLink {
  conversationId: string | null;
}
