import { API_PATHS } from "../api.config";
import {
  requestInternalBlob,
  requestInternalJson,
  requestInternalJsonOrNotFound,
} from "../client/api.client";
import {
  parseCareerApplicationDetail,
  parseCareerApplicationListResult,
  parseServiceRequestDetail,
  parseServiceRequestListResult,
} from "../parsers/submissions.parse";
import type {
  CareerApplicationListQuery,
  CareerApplicationStatusInput,
  ServiceRequestListQuery,
  ServiceRequestStatusInput,
  SubmissionFileDownload,
} from "../types/submissions.types";

function buildQuery(query: {
  page?: number;
  pageSize?: number;
  status?: string;
  from?: string;
  to?: string;
  departmentId?: string;
}) {
  const params = new URLSearchParams();
  if (query.page != null) params.set("page", String(query.page));
  if (query.pageSize != null) params.set("pageSize", String(query.pageSize));
  if (query.status) params.set("status", query.status);
  if (query.from) params.set("from", query.from);
  if (query.to) params.set("to", query.to);
  if (query.departmentId) params.set("departmentId", query.departmentId);
  return params.toString();
}

function buildListPath(query: ServiceRequestListQuery = {}) {
  const qs = buildQuery(query);
  return qs
    ? `${API_PATHS.submissions.serviceRequests.list}?${qs}`
    : API_PATHS.submissions.serviceRequests.list;
}

function buildCareerApplicationListPath(
  query: CareerApplicationListQuery = {},
) {
  const qs = buildQuery(query);
  return qs
    ? `${API_PATHS.submissions.careerApplications.list}?${qs}`
    : API_PATHS.submissions.careerApplications.list;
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

export const submissionsApi = {
  serviceRequests: {
    list: async (query: ServiceRequestListQuery = {}, signal?: AbortSignal) =>
      parseServiceRequestListResult(
        await requestInternalJson(buildListPath(query), { signal }),
      ),

    /** Resolves to null when the request does not exist (404). */
    byId: async (id: string, signal?: AbortSignal) => {
      const payload = await requestInternalJsonOrNotFound(
        API_PATHS.submissions.serviceRequests.byId(id),
        { signal },
      );
      return payload === null ? null : parseServiceRequestDetail(payload);
    },

    changeStatus: async (id: string, input: ServiceRequestStatusInput) =>
      parseServiceRequestDetail(
        await requestInternalJson(
          API_PATHS.submissions.serviceRequests.status(id),
          {
            method: "POST",
            body: JSON.stringify({
              status: input.status,
              reason: input.reason.trim(),
              expectedWorkflowVersion: input.expectedWorkflowVersion,
            }),
          },
        ),
      ),

    /** Only a file that passed the malware scan is served (anything else is 404). */
    downloadAttachment: async (
      id: string,
      attachmentId: string,
      signal?: AbortSignal,
    ): Promise<SubmissionFileDownload> => {
      const { blob, headers } = await requestInternalBlob(
        API_PATHS.submissions.serviceRequests.attachment(id, attachmentId),
        { signal },
      );
      return {
        blob,
        fileName: fileNameFromDisposition(headers.get("content-disposition")),
      };
    },
  },

  careerApplications: {
    list: async (
      query: CareerApplicationListQuery = {},
      signal?: AbortSignal,
    ) =>
      parseCareerApplicationListResult(
        await requestInternalJson(buildCareerApplicationListPath(query), {
          signal,
        }),
      ),

    /** Resolves to null when the application does not exist (404). */
    byId: async (id: string, signal?: AbortSignal) => {
      const payload = await requestInternalJsonOrNotFound(
        API_PATHS.submissions.careerApplications.byId(id),
        { signal },
      );
      return payload === null ? null : parseCareerApplicationDetail(payload);
    },

    changeStatus: async (id: string, input: CareerApplicationStatusInput) =>
      parseCareerApplicationDetail(
        await requestInternalJson(
          API_PATHS.submissions.careerApplications.status(id),
          {
            method: "POST",
            body: JSON.stringify({
              status: input.status,
              reason: input.reason.trim(),
              expectedWorkflowVersion: input.expectedWorkflowVersion,
            }),
          },
        ),
      ),

    /** Only a CV that passed the malware scan is served (anything else is 404). */
    downloadCv: async (
      id: string,
      signal?: AbortSignal,
    ): Promise<SubmissionFileDownload> => {
      const { blob, headers } = await requestInternalBlob(
        API_PATHS.submissions.careerApplications.cv(id),
        { signal },
      );
      return {
        blob,
        fileName: fileNameFromDisposition(headers.get("content-disposition")),
      };
    },
  },
} as const;
