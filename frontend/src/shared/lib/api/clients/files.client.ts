import { API_PATHS } from "../api.config";
import {
  requestInternalBlob,
  requestInternalJson,
  requestInternalJsonOrNotFound,
} from "../client/api.client";
import {
  parseRepositoryExternalLink,
  parseRepositoryExternalLinkListResult,
  parseRepositoryFile,
  parseRepositoryFileListResult,
  parseRepositoryFileVersions,
} from "../parsers/files.parse";
import type {
  RepositoryExternalLinkCreateInput,
  RepositoryExternalLinkLifecycleInput,
  RepositoryExternalLinkListQuery,
  RepositoryExternalLinkUpdateInput,
  RepositoryFileDownload,
  RepositoryFileLifecycleInput,
  RepositoryFileListQuery,
  RepositoryFileMetadataInput,
  RepositoryFileReplaceInput,
  RepositoryFileUploadInput,
} from "../types/files.types";

/** Mirrors FilesRepositoryUploadPolicy. The backend re-checks all of it; this lets the UI refuse early and clearly. */
export const FILE_MAX_SIZE_BYTES = 104_857_600;
export const FILE_MAX_DISPLAY_NAME = 255;
export const FILE_MAX_DESCRIPTION = 4_000;

/** Allowed extensions and the ONE content type the backend accepts for each ("extension and content type must agree"). */
export const FILE_EXTENSION_CONTENT_TYPES: Readonly<Record<string, string>> = {
  ".pdf": "application/pdf",
  ".docx":
    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
  ".xlsx": "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
  ".pptx":
    "application/vnd.openxmlformats-officedocument.presentationml.presentation",
  ".txt": "text/plain",
  ".csv": "text/csv",
  ".jpg": "image/jpeg",
  ".jpeg": "image/jpeg",
  ".png": "image/png",
  ".webp": "image/webp",
};

/** Value for an `<input type="file" accept>`. */
export const FILE_ACCEPT = Object.keys(FILE_EXTENSION_CONTENT_TYPES).join(",");

function extensionOf(name: string) {
  const dot = name.lastIndexOf(".");
  return dot < 0 ? "" : name.slice(dot).toLowerCase();
}

/** A user-facing reason the file cannot be uploaded, or null when it looks acceptable. */
export function validateUploadFile(file: File): string | null {
  if (file.size === 0) {
    return "That file is empty.";
  }
  if (file.size > FILE_MAX_SIZE_BYTES) {
    return "That file is too large. The limit is 100 MB.";
  }
  if (!(extensionOf(file.name) in FILE_EXTENSION_CONTENT_TYPES)) {
    return `Unsupported file type. Allowed: ${Object.keys(FILE_EXTENSION_CONTENT_TYPES).join(", ")}.`;
  }
  return null;
}

/**
 * Browsers report a `File.type` from the OS registry (e.g. `.csv` is often `application/vnd.ms-excel` on Windows),
 * which the backend rejects when it disagrees with the extension. Re-wrap the file with the type the backend expects.
 */
export function withBackendContentType(file: File): File {
  const expected = FILE_EXTENSION_CONTENT_TYPES[extensionOf(file.name)];
  return expected && file.type !== expected
    ? new File([file], file.name, {
        type: expected,
        lastModified: file.lastModified,
      })
    : file;
}

function buildFilesListPath(query: RepositoryFileListQuery = {}) {
  const params = new URLSearchParams();
  if (query.page != null) params.set("page", String(query.page));
  if (query.pageSize != null) params.set("pageSize", String(query.pageSize));
  if (query.includeArchived != null) {
    params.set("includeArchived", String(query.includeArchived));
  }
  if (query.projectId) params.set("projectId", query.projectId);

  const qs = params.toString();
  return qs ? `${API_PATHS.files.list}?${qs}` : API_PATHS.files.list;
}

function buildExternalLinksListPath(
  query: RepositoryExternalLinkListQuery = {},
) {
  const params = new URLSearchParams();
  if (query.page != null) params.set("page", String(query.page));
  if (query.pageSize != null) params.set("pageSize", String(query.pageSize));
  if (query.includeArchived != null) {
    params.set("includeArchived", String(query.includeArchived));
  }

  const qs = params.toString();
  return qs
    ? `${API_PATHS.files.links.list}?${qs}`
    : API_PATHS.files.links.list;
}

function fileNameFromDisposition(header: string | null): string | null {
  if (!header) return null;
  const encoded = /filename\*=UTF-8''([^;]+)/i.exec(header);
  if (encoded) {
    try {
      return decodeURIComponent(encoded[1]);
    } catch {
      /* fall through to the plain form */
    }
  }
  const plain = /filename="?([^";]+)"?/i.exec(header);
  return plain ? plain[1] : null;
}

const jsonBody = (body: unknown) => JSON.stringify(body);

export const filesApi = {
  list: async (query: RepositoryFileListQuery = {}, signal?: AbortSignal) =>
    parseRepositoryFileListResult(
      await requestInternalJson(buildFilesListPath(query), { signal }),
    ),

  /** null when the file does not exist or is not visible to the caller (404). */
  byId: async (repositoryFileId: string, signal?: AbortSignal) => {
    const payload = await requestInternalJsonOrNotFound(
      API_PATHS.files.byId(repositoryFileId),
      { signal },
    );
    return payload === null ? null : parseRepositoryFile(payload);
  },

  versions: async (repositoryFileId: string, signal?: AbortSignal) =>
    parseRepositoryFileVersions(
      await requestInternalJson(API_PATHS.files.versions(repositoryFileId), {
        signal,
      }),
    ),

  /**
   * multipart/form-data with `file`, optional `displayName` / `description` / `projectId`
   * (the backend rejects any other field).
   * The API client leaves Content-Type unset for FormData so the browser adds the multipart boundary.
   * Failure statuses to expect: 400 validation, 403 project denied, 404 project missing, 413 too large,
   * 422 content rejected, 503 scanner unavailable.
   */
  upload: async (input: RepositoryFileUploadInput, signal?: AbortSignal) => {
    const form = new FormData();
    form.append("file", withBackendContentType(input.file));
    if (input.displayName?.trim()) {
      form.append("displayName", input.displayName.trim());
    }
    if (input.description?.trim()) {
      form.append("description", input.description.trim());
    }
    if (input.projectId?.trim()) {
      form.append("projectId", input.projectId.trim());
    }
    if (input.visibilityChannel) {
      form.append("visibilityChannel", input.visibilityChannel);
    }
    if (input.visibilityDepartmentId?.trim()) {
      form.append("departmentId", input.visibilityDepartmentId.trim());
    }
    return parseRepositoryFile(
      await requestInternalJson(API_PATHS.files.upload, {
        method: "POST",
        body: form,
        signal,
      }),
    );
  },

  /** JSON PATCH. `rowVersion` required; at least one of displayName/description. */
  updateMetadata: async (
    repositoryFileId: string,
    input: RepositoryFileMetadataInput,
    signal?: AbortSignal,
  ) =>
    parseRepositoryFile(
      await requestInternalJson(API_PATHS.files.byId(repositoryFileId), {
        method: "PATCH",
        body: jsonBody({
          rowVersion: input.rowVersion,
          ...(input.displayName !== undefined
            ? { displayName: input.displayName.trim() }
            : {}),
          ...(input.description !== undefined
            ? { description: input.description?.trim() || null }
            : {}),
        }),
        signal,
      }),
    ),

  /** multipart/form-data with exactly `file` and `rowVersion` (non-empty Guid). Creates a new version. */
  replace: async (
    repositoryFileId: string,
    input: RepositoryFileReplaceInput,
    signal?: AbortSignal,
  ) => {
    const form = new FormData();
    form.append("file", withBackendContentType(input.file));
    form.append("rowVersion", input.rowVersion);
    return parseRepositoryFile(
      await requestInternalJson(API_PATHS.files.replace(repositoryFileId), {
        method: "POST",
        body: form,
        signal,
      }),
    );
  },

  archive: async (
    repositoryFileId: string,
    input: RepositoryFileLifecycleInput,
    signal?: AbortSignal,
  ) =>
    parseRepositoryFile(
      await requestInternalJson(API_PATHS.files.archive(repositoryFileId), {
        method: "POST",
        body: jsonBody({ rowVersion: input.rowVersion }),
        signal,
      }),
    ),

  restore: async (
    repositoryFileId: string,
    input: RepositoryFileLifecycleInput,
    signal?: AbortSignal,
  ) =>
    parseRepositoryFile(
      await requestInternalJson(API_PATHS.files.restore(repositoryFileId), {
        method: "POST",
        body: jsonBody({ rowVersion: input.rowVersion }),
        signal,
      }),
    ),

  /**
   * Streams the bytes through the authenticated client (cookie + refresh), since a bare link cannot carry the CSRF
   * header. 422 means the version is not scanned Clean; 503 means the store/scanner is unavailable.
   */
  download: async (
    repositoryFileId: string,
    versionId?: string | null,
    signal?: AbortSignal,
  ): Promise<RepositoryFileDownload> => {
    const path = versionId
      ? `${API_PATHS.files.download(repositoryFileId)}?versionId=${encodeURIComponent(versionId)}`
      : API_PATHS.files.download(repositoryFileId);
    const { blob, headers } = await requestInternalBlob(path, { signal });
    return {
      blob,
      fileName: fileNameFromDisposition(headers.get("content-disposition")),
    };
  },

  links: {
    list: async (
      query: RepositoryExternalLinkListQuery = {},
      signal?: AbortSignal,
    ) =>
      parseRepositoryExternalLinkListResult(
        await requestInternalJson(buildExternalLinksListPath(query), {
          signal,
        }),
      ),

    create: async (
      input: RepositoryExternalLinkCreateInput,
      signal?: AbortSignal,
    ) =>
      parseRepositoryExternalLink(
        await requestInternalJson(API_PATHS.files.links.create, {
          method: "POST",
          body: jsonBody({
            displayName: input.displayName.trim(),
            url: input.url.trim(),
            description: input.description?.trim() || null,
            ...(input.kind ? { kind: input.kind } : {}),
            ...(input.visibilityChannel
              ? { visibilityChannel: input.visibilityChannel }
              : {}),
            ...(input.visibilityDepartmentId?.trim()
              ? { departmentId: input.visibilityDepartmentId.trim() }
              : {}),
          }),
          signal,
        }),
      ),

    /** JSON PATCH. `rowVersion` required; at least one of displayName/url/description. */
    update: async (
      externalLinkId: string,
      input: RepositoryExternalLinkUpdateInput,
      signal?: AbortSignal,
    ) =>
      parseRepositoryExternalLink(
        await requestInternalJson(API_PATHS.files.links.byId(externalLinkId), {
          method: "PATCH",
          body: jsonBody({
            rowVersion: input.rowVersion,
            ...(input.displayName !== undefined
              ? { displayName: input.displayName.trim() }
              : {}),
            ...(input.url !== undefined ? { url: input.url.trim() } : {}),
            ...(input.description !== undefined
              ? { description: input.description?.trim() || null }
              : {}),
          }),
          signal,
        }),
      ),

    archive: async (
      externalLinkId: string,
      input: RepositoryExternalLinkLifecycleInput,
      signal?: AbortSignal,
    ) =>
      parseRepositoryExternalLink(
        await requestInternalJson(API_PATHS.files.links.archive(externalLinkId), {
          method: "POST",
          body: jsonBody({ rowVersion: input.rowVersion }),
          signal,
        }),
      ),

    restore: async (
      externalLinkId: string,
      input: RepositoryExternalLinkLifecycleInput,
      signal?: AbortSignal,
    ) =>
      parseRepositoryExternalLink(
        await requestInternalJson(API_PATHS.files.links.restore(externalLinkId), {
          method: "POST",
          body: jsonBody({ rowVersion: input.rowVersion }),
          signal,
        }),
      ),
  },
} as const;
