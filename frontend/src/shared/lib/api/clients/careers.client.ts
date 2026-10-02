import { API_PATHS } from "../api.config";
import { requestInternalJson } from "../client/api.client";
import { newOperationId } from "../operation-id";
import {
  parseCareerManagementCapabilities,
  parsePublicCareerOpportunityPage,
  parsePublishedCareerOpportunity,
} from "../parsers/careers.parse";
import type { CreatePublishedCareerOpportunityInput } from "../types/careers.types";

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
} as const;
