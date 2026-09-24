import { API_PATHS } from "./api.config";
import {
  createInternalEmptyMutation,
  createInternalEmptyMutationById,
  createInternalJsonMutation,
} from "./mutation";
import { parseCreateEmployeeResult } from "./parsers/employees.parse";
import type {
  CreateEmployeeInput,
  EstablishBrowserSessionInput,
} from "./types";

/**
 * Browser-safe mutation surface. Prefer this from client components when you
 * only need writes — mirrors the WebClone `api.browser` split.
 */
export const apiBrowser = {
  session: {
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
    create: createInternalJsonMutation<
      CreateEmployeeInput,
      ReturnType<typeof parseCreateEmployeeResult>
    >({
      path: API_PATHS.employees.create,
      method: "POST",
      parse: parseCreateEmployeeResult,
    }),
  },
  activation: {
    send: createInternalEmptyMutationById({
      pathForId: API_PATHS.activation.send,
      method: "POST",
    }),
  },
} as const;
