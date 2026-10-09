import { API_PATHS } from "./api.config";
import { calendarApi } from "./clients/calendar.client";
import { careersApi } from "./clients/careers.client";
import { chatApi } from "./clients/chat.client";
import { filesApi } from "./clients/files.client";
import { leaveApi } from "./clients/leave.client";
import { projectsApi } from "./clients/projects.client";
import { reportsApi } from "./clients/reports.client";
import { notesApi } from "./clients/notes.client";
import { secretsApi } from "./clients/secrets.client";
import { submissionsApi } from "./clients/submissions.client";
import { tasksApi } from "./clients/tasks.client";
import { vendorsApi } from "./clients/vendors.client";
import { websiteApi } from "./clients/website.client";
import { requestInternalBlob, requestInternalJson } from "./client/api.client";
import { isNotFoundError } from "./errors";
import {
  createInternalEmptyMutation,
  createInternalJsonMutation,
  createInternalJsonMutationById,
} from "./mutation";
import {
  createInternalResourceGet,
  createInternalResourceGetOrNullById,
} from "./resource";
import { parseCurrentEmployee } from "./parsers/session.parse";
import {
  parseProfileActivityResult,
  parseProfileDetail,
  parseProfileListResult,
  parsePublicProfile,
} from "./parsers/profiles.parse";
import type {
  EstablishBrowserSessionInput,
  ProfileActivityQuery,
  ProfileListQuery,
  ProfilePatchInput,
} from "./types";

function buildProfileListPath(query: ProfileListQuery = {}) {
  const params = new URLSearchParams();
  if (query.page != null) {
    params.set("page", String(query.page));
  }
  if (query.pageSize != null) {
    params.set("pageSize", String(query.pageSize));
  }
  if (query.departmentId) {
    params.set("departmentId", query.departmentId);
  }
  if (query.search) {
    params.set("search", query.search);
  }

  const qs = params.toString();
  return qs ? `${API_PATHS.profiles.list}?${qs}` : API_PATHS.profiles.list;
}

/** The avatar image of an employee (the caller when no id is given); null when none has been uploaded (404). */
async function getAvatar(
  employeeId?: string,
  signal?: AbortSignal,
): Promise<Blob | null> {
  const path = employeeId
    ? API_PATHS.profiles.avatarById(employeeId)
    : API_PATHS.profiles.meAvatar;
  try {
    return (await requestInternalBlob(path, { signal })).blob;
  } catch (error) {
    if (isNotFoundError(error)) return null;
    throw error;
  }
}

/**
 * Replaces the caller's avatar. multipart/form-data with exactly one `file` field (PNG, JPEG or WebP, up to 2 MB).
 * The backend overwrites the stored image in place, so there is no id or version to track. Failure statuses to
 * expect: 400 not an accepted image, 413 too large.
 */
async function uploadMyAvatar(file: File, signal?: AbortSignal): Promise<void> {
  const form = new FormData();
  form.append("file", file);
  await requestInternalJson(API_PATHS.profiles.meAvatar, {
    method: "PATCH",
    body: form,
    signal,
  });
}

export const api = {
  session: {
    me: createInternalResourceGet({
      path: API_PATHS.session.me,
      parse: parseCurrentEmployee,
    }),
    establish: createInternalJsonMutation<EstablishBrowserSessionInput, void>({
      path: API_PATHS.session.establish,
      method: "POST",
    }),
    logout: createInternalEmptyMutation({
      path: API_PATHS.session.logout,
      method: "POST",
    }),
  },
  profiles: {
    list: async (query: ProfileListQuery = {}, signal?: AbortSignal) => {
      const payload = await requestInternalJson(buildProfileListPath(query), {
        signal,
      });
      return parseProfileListResult(payload);
    },
    me: createInternalResourceGet({
      path: API_PATHS.profiles.me,
      parse: parseProfileDetail,
    }),
    byId: createInternalResourceGetOrNullById({
      pathForId: API_PATHS.profiles.byId,
      parse: parseProfileDetail,
    }),
    /** A colleague's public-safe profile for the `/{username}` route; null (404) for an unknown username. */
    byUsername: createInternalResourceGetOrNullById({
      pathForId: API_PATHS.profiles.byUsername,
      parse: parsePublicProfile,
    }),
    patchMe: createInternalJsonMutation<
      ProfilePatchInput,
      ReturnType<typeof parseProfileDetail>
    >({
      path: API_PATHS.profiles.me,
      method: "PATCH",
      parse: parseProfileDetail,
    }),
    avatar: getAvatar,
    /** The caller's own succeeded actions, newest first (20 per page by default). */
    activity: async (
      query: ProfileActivityQuery = {},
      signal?: AbortSignal,
    ) => {
      const params = new URLSearchParams();
      if (query.page != null) params.set("page", String(query.page));
      if (query.pageSize != null)
        params.set("pageSize", String(query.pageSize));
      const qs = params.toString();
      const path = qs
        ? `${API_PATHS.profiles.meActivity}?${qs}`
        : API_PATHS.profiles.meActivity;
      return parseProfileActivityResult(
        await requestInternalJson(path, { signal }),
      );
    },
    uploadMyAvatar,
    patchById: createInternalJsonMutationById<
      ProfilePatchInput,
      ReturnType<typeof parseProfileDetail>
    >({
      pathForId: API_PATHS.profiles.byId,
      method: "PATCH",
      parse: parseProfileDetail,
    }),
  },
  calendar: calendarApi,
  careers: careersApi,
  chat: chatApi,
  submissions: submissionsApi,
  tasks: tasksApi,
  files: filesApi,
  projects: projectsApi,
  reports: reportsApi,
  notes: notesApi,
  website: websiteApi,
  secrets: secretsApi,
  vendors: vendorsApi,
  leave: leaveApi,
  /** Path map for modules whose typed clients will land with their UI work. */
  paths: API_PATHS,
} as const;
