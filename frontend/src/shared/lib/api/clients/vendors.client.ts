import { API_PATHS } from "../api.config";
import {
  requestInternalJson,
  requestInternalJsonOrNotFound,
} from "../client/api.client";
import {
  parseVendorCapabilities,
  parseVendorDetail,
  parseVendorListResult,
} from "../parsers/vendors.parse";
import type {
  VendorCreateInput,
  VendorListQuery,
  VendorUpdateInput,
} from "../types/vendors.types";

function buildListPath(query: VendorListQuery) {
  const params = new URLSearchParams();
  if (query.page != null) params.set("page", String(query.page));
  if (query.pageSize != null) params.set("pageSize", String(query.pageSize));
  if (query.includeArchived) params.set("includeArchived", "true");
  const qs = params.toString();
  return qs ? `${API_PATHS.vendors.list}?${qs}` : API_PATHS.vendors.list;
}

/**
 * Vendor Directory (`/api/v1/vendors`, D-012). The list is 403 without view authority; a vendor the caller may not
 * open is an indistinguishable 404. Update/archive/restore carry the current `rowVersion`; a stale one is a 409.
 */
export const vendorsApi = {
  capabilities: async (signal?: AbortSignal) =>
    parseVendorCapabilities(
      await requestInternalJson(API_PATHS.vendors.capabilities, { signal }),
    ),

  list: async (query: VendorListQuery = {}, signal?: AbortSignal) =>
    parseVendorListResult(
      await requestInternalJson(buildListPath(query), { signal }),
    ),

  /** Resolves to null when the vendor does not exist or the caller may not open it (404). */
  byId: async (vendorId: string, signal?: AbortSignal) => {
    const payload = await requestInternalJsonOrNotFound(
      API_PATHS.vendors.byId(vendorId),
      { signal },
    );
    return payload === null ? null : parseVendorDetail(payload);
  },

  create: async (input: VendorCreateInput) =>
    parseVendorDetail(
      await requestInternalJson(API_PATHS.vendors.list, {
        method: "POST",
        body: JSON.stringify(input),
      }),
    ),

  update: async (vendorId: string, input: VendorUpdateInput) =>
    parseVendorDetail(
      await requestInternalJson(API_PATHS.vendors.byId(vendorId), {
        method: "PUT",
        body: JSON.stringify(input),
      }),
    ),

  archive: async (vendorId: string, rowVersion: string) =>
    parseVendorDetail(
      await requestInternalJson(API_PATHS.vendors.archive(vendorId), {
        method: "POST",
        body: JSON.stringify({ rowVersion }),
      }),
    ),

  restore: async (vendorId: string, rowVersion: string) =>
    parseVendorDetail(
      await requestInternalJson(API_PATHS.vendors.restore(vendorId), {
        method: "POST",
        body: JSON.stringify({ rowVersion }),
      }),
    ),
} as const;
