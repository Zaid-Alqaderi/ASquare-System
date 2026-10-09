import { API_PATHS } from "../api.config";
import {
  requestInternalJson,
  requestInternalJsonOrNotFound,
} from "../client/api.client";
import { newOperationId } from "../operation-id";
import {
  parseCareerManagementCapabilities,
  parseCareerOpportunityDetail,
  parsePublicCareerOpportunityPage,
  parsePublishedCareerOpportunity,
} from "../parsers/careers.parse";
import type {
  CreatePublishedCareerOpportunityInput,
  UpdatePublishedCareerOpportunityInput,
} from "../types/careers.types";

export const careersApi = {
  listPublished: async (signal?: AbortSignal) =>
    parsePublicCareerOpportunityPage(
      await requestInternalJson(
        `${API_PATHS.careers.publicList}?page=1&pageSize=50`,
        { signal },
      ),
    ),

  capabilities: async (signal?: AbortSignal) =>
    parseCareerManagementCapabilities(
      await requestInternalJson(API_PATHS.careers.capabilities, { signal }),
    ),

  createPublished: async (input: CreatePublishedCareerOpportunityInput) =>
    parsePublishedCareerOpportunity(
      await requestInternalJson(API_PATHS.careers.management, {
        method: "POST",
        headers: { "X-Correlation-Id": newOperationId() },
        body: JSON.stringify(input),
      }),
    ),

  /** Resolves to null when the opportunity does not exist or the caller may not view it (404). */
  byId: async (opportunityId: string, signal?: AbortSignal) => {
    const payload = await requestInternalJsonOrNotFound(
      API_PATHS.careers.byId(opportunityId),
      { signal },
    );
    return payload === null ? null : parseCareerOpportunityDetail(payload);
  },

  update: async (
    opportunityId: string,
    input: UpdatePublishedCareerOpportunityInput,
  ) =>
    parseCareerOpportunityDetail(
      await requestInternalJson(API_PATHS.careers.byId(opportunityId), {
        method: "PUT",
        body: JSON.stringify(input),
      }),
    ),

  archive: async (opportunityId: string, rowVersion: string) =>
    parseCareerOpportunityDetail(
      await requestInternalJson(API_PATHS.careers.archive(opportunityId), {
        method: "POST",
        body: JSON.stringify({ rowVersion }),
      }),
    ),
} as const;
