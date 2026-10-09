// Mirrors A.Square.InternalSystem.FilesRepository (FilesRepositoryContracts.cs).

export const FILE_SCAN_STATUSES = [
  "Pending",
  "Clean",
  "Malicious",
  "Failed",
] as const;
export type FileScanStatus = (typeof FILE_SCAN_STATUSES)[number];

/** Mirrors RepositoryFileVisibilityChannel (D-049). Independent of upload-type classification and ProjectId. */
export const VISIBILITY_CHANNELS = [
  "General",
  "Department",
  "AdministrationOnly",
] as const;
export type VisibilityChannel = (typeof VISIBILITY_CHANNELS)[number];

/** Mirrors RepositoryExternalLinkKind (D-049). */
export const EXTERNAL_LINK_KINDS = ["Drive", "Video", "Reel", "Other"] as const;
export type ExternalLinkKind = (typeof EXTERNAL_LINK_KINDS)[number];

export interface RepositoryFileVersion {
  id: string;
  versionNumber: number;
  originalFileName: string;
  uploadedAt: string;
  uploadedByEmployeeId: string;
  /** MIME type */
  contentType: string;
  sizeBytes: number;
  scanStatus: FileScanStatus;
}

export interface RepositoryFile {
  id: string;
  displayName: string;
  description: string | null;
  ownerEmployeeId: string;
  currentVersionId: string;
  createdAt: string;
  updatedAt: string;
  archivedAt: string | null;
  archivedByEmployeeId: string | null;
  isArchived: boolean;
  rowVersion: string;
  currentVersion: RepositoryFileVersion;
  /** Project this file is attached to (migration `AddProjectLinkToRepositoryFiles`, D-041); null outside any project. */
  projectId: string | null;
  /** Audience channel (D-049); independent of projectId and upload-type classification. Immutable after upload. */
  visibilityChannel: VisibilityChannel;
  /** Set only when visibilityChannel is "Department". */
  visibilityDepartmentId: string | null;
}

export interface RepositoryFileListResult {
  items: RepositoryFile[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface RepositoryFileListQuery {
  page?: number;
  pageSize?: number;
  includeArchived?: boolean;
  /** Scopes to one project (migration `AddProjectLinkToRepositoryFiles`, D-041). */
  projectId?: string | null;
}

/** multipart/form-data; optional `projectId` attaches the file to a project (D-041). */
export interface RepositoryFileUploadInput {
  file: File;
  displayName?: string;
  description?: string;
  /** When set, the file is stored under that project and only visible to its members. */
  projectId?: string | null;
  /** Audience channel (D-049); defaults to "General" when omitted. */
  visibilityChannel?: VisibilityChannel;
  /** Required when visibilityChannel is "Department". */
  visibilityDepartmentId?: string | null;
}

/** multipart/form-data; exactly `file` and `rowVersion`. */
export interface RepositoryFileReplaceInput {
  file: File;
  rowVersion: string;
}

export interface RepositoryFileMetadataInput {
  rowVersion: string;
  displayName?: string;
  description?: string | null;
}

export interface RepositoryFileLifecycleInput {
  rowVersion: string;
}

export interface RepositoryFileDownload {
  blob: Blob;
  /** File name from Content-Disposition when the server sent one. */
  fileName: string | null;
}

/** A named pointer to external content (Drive, external video or Reels link); no bytes pass through this system. */
export interface RepositoryExternalLink {
  id: string;
  displayName: string;
  url: string;
  description: string | null;
  ownerEmployeeId: string;
  createdAt: string;
  updatedAt: string;
  archivedAt: string | null;
  archivedByEmployeeId: string | null;
  isArchived: boolean;
  rowVersion: string;
  /** The kind of content this link points to (D-049). Immutable after creation. */
  kind: ExternalLinkKind;
  /** Audience channel (D-049); independent of upload-type classification. Immutable after creation. */
  visibilityChannel: VisibilityChannel;
  /** Set only when visibilityChannel is "Department". */
  visibilityDepartmentId: string | null;
}

export interface RepositoryExternalLinkListResult {
  items: RepositoryExternalLink[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface RepositoryExternalLinkListQuery {
  page?: number;
  pageSize?: number;
  includeArchived?: boolean;
}

export interface RepositoryExternalLinkCreateInput {
  displayName: string;
  url: string;
  description?: string;
  kind?: ExternalLinkKind;
  visibilityChannel?: VisibilityChannel;
  visibilityDepartmentId?: string | null;
}

export interface RepositoryExternalLinkUpdateInput {
  rowVersion: string;
  displayName?: string;
  url?: string;
  description?: string | null;
}

export interface RepositoryExternalLinkLifecycleInput {
  rowVersion: string;
}
