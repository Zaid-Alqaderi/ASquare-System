// Mirrors A.Square.InternalSystem.FilesRepository (FilesRepositoryContracts.cs).

export const FILE_SCAN_STATUSES = [
  "Pending",
  "Clean",
  "Malicious",
  "Failed",
] as const;
export type FileScanStatus = (typeof FILE_SCAN_STATUSES)[number];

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
