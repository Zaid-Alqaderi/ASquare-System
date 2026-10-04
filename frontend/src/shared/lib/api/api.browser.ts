import { API_PATHS } from "./api.config";
import {
  createInternalEmptyMutation,
  createInternalJsonMutation,
} from "./mutation";
import type { EstablishBrowserSessionInput } from "./types";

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
} as const;
