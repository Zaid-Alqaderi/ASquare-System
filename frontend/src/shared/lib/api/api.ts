import { API_PATHS } from "./api.config";
import { requestInternalJson } from "./client/api.client";
import {
  createInternalEmptyMutation,
  createInternalEmptyMutationById,
  createInternalJsonMutation,
  createInternalJsonMutationById,
} from "./mutation";
import {
  createInternalResourceGet,
  createInternalResourceGetOrNullById,
} from "./resource";
import {
  parseCreateEmployeeResult,
  parseEmployeeDirectoryList,
} from "./parsers/employees.parse";
import { parseCurrentEmployee } from "./parsers/session.parse";
import {
  parseProfileDetail,
  parseProfileListResult,
} from "./parsers/profiles.parse";
import type {
  CreateEmployeeInput,
  EstablishBrowserSessionInput,
  ProfileListQuery,
  ProfilePatchInput,
  UpdateEmployeeInput,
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
  employees: {
    list: createInternalResourceGet({
      path: API_PATHS.employees.list,
      parse: parseEmployeeDirectoryList,
    }),
    create: createInternalJsonMutation<
      CreateEmployeeInput,
      ReturnType<typeof parseCreateEmployeeResult>
    >({
      path: API_PATHS.employees.create,
      method: "POST",
      parse: parseCreateEmployeeResult,
    }),
    update: createInternalJsonMutationById<UpdateEmployeeInput, void>({
      pathForId: API_PATHS.employees.byId,
      method: "PUT",
    }),
    suspend: createInternalEmptyMutationById({
      pathForId: API_PATHS.employees.suspend,
      method: "POST",
    }),
    reactivate: createInternalEmptyMutationById({
      pathForId: API_PATHS.employees.reactivate,
      method: "POST",
    }),
    offboard: createInternalEmptyMutationById({
      pathForId: API_PATHS.employees.offboard,
      method: "POST",
    }),
  },
  activation: {
    send: createInternalEmptyMutationById({
      pathForId: API_PATHS.activation.send,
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
    patchMe: createInternalJsonMutation<
      ProfilePatchInput,
      ReturnType<typeof parseProfileDetail>
    >({
      path: API_PATHS.profiles.me,
      method: "PATCH",
      parse: parseProfileDetail,
    }),
    patchById: createInternalJsonMutationById<
      ProfilePatchInput,
      ReturnType<typeof parseProfileDetail>
    >({
      pathForId: API_PATHS.profiles.byId,
      method: "PATCH",
      parse: parseProfileDetail,
    }),
  },
  /** Path map for modules whose typed clients will land with their UI work. */
  paths: API_PATHS,
} as const;
