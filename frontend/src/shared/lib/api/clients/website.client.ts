import { API_PATHS } from "../api.config";
import { requestInternalJson } from "../client/api.client";
import {
  parseCmsAccessLink,
  parseWebsiteApiClientRotation,
  parseWebsiteApiClientStatus,
  parseWebsiteSettings,
} from "../parsers/website.parse";
import type { WebsiteSettingsInput } from "../types/website.types";

export const websiteApi = {
  settings: {
    get: async (signal?: AbortSignal) =>
      parseWebsiteSettings(
        await requestInternalJson(API_PATHS.website.settings, { signal }),
      ),
    /** Replaces every setting at once; 409 when `expectedRowVersion` is stale, 422 when a value is invalid. */
    update: async (input: WebsiteSettingsInput, signal?: AbortSignal) =>
      parseWebsiteSettings(
        await requestInternalJson(API_PATHS.website.settings, {
          method: "PUT",
          body: JSON.stringify(input),
          signal,
        }),
      ),
  },

  /** The public site's machine client (`main-website-api`). Only its status is ever readable. */
  apiClient: {
    get: async (signal?: AbortSignal) =>
      parseWebsiteApiClientStatus(
        await requestInternalJson(API_PATHS.website.apiClient, { signal }),
      ),
    /** Issues a new credential (the old ones keep working) and returns its secret ONCE. */
    rotate: async (signal?: AbortSignal) =>
      parseWebsiteApiClientRotation(
        await requestInternalJson(API_PATHS.website.apiClientRotate, {
          method: "POST",
          signal,
        }),
      ),
    /** Revokes every credential except the newest. */
    revokePrevious: async (signal?: AbortSignal) =>
      parseWebsiteApiClientStatus(
        await requestInternalJson(API_PATHS.website.apiClientRevokePrevious, {
          method: "POST",
          signal,
        }),
      ),
  },

  /**
   * A one-time link into the CMS for the signed-in employee (valid 60 seconds, once). Its origin is server
   * configuration, never a setting of this panel.
   */
  cmsAccess: {
    issue: async (signal?: AbortSignal) =>
      parseCmsAccessLink(
        await requestInternalJson(API_PATHS.website.cmsAccess, {
          method: "POST",
          signal,
        }),
      ),
  },
} as const;
