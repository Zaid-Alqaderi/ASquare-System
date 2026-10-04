import { API_PATHS } from "../api.config";
import { requestInternalBlob, requestInternalJson, requestInternalJsonOrNotFound } from "../client/api.client";
import { FILE_ACCEPT, validateUploadFile, withBackendContentType } from "./files.client";
import { parseReportCapabilities, parseReportDetail, parseReportList } from "../parsers/reports.parse";
import type { ReportListQuery, ReportReviewInput, ReportUpdateInput, ReportWriteInput } from "../types/reports.types";

const json = (body: unknown) => JSON.stringify(body);
const fileName = (header: string | null) => {
  if (!header) return null;
  const encoded = /filename\*=UTF-8''([^;]+)/i.exec(header);
  if (encoded) try { return decodeURIComponent(encoded[1]); } catch { /* use plain */ }
  return /filename="?([^";]+)"?/i.exec(header)?.[1] ?? null;
};
function listPath(query: ReportListQuery = {}) {
  const p = new URLSearchParams(); if (query.view) p.set("view",query.view); if (query.status) p.set("status",query.status);
  if (query.page) p.set("page",String(query.page)); if (query.pageSize) p.set("pageSize",String(query.pageSize));
  return p.size ? `${API_PATHS.reports.list}?${p}` : API_PATHS.reports.list;
}
export { FILE_ACCEPT as REPORT_FILE_ACCEPT, validateUploadFile as validateReportFile };
export const reportsApi = {
  capabilities: async (signal?: AbortSignal) => parseReportCapabilities(await requestInternalJson(API_PATHS.reports.capabilities,{signal})),
  list: async (query: ReportListQuery = {}, signal?: AbortSignal) => parseReportList(await requestInternalJson(listPath(query),{signal})),
  byId: async (id: string, signal?: AbortSignal) => { const value = await requestInternalJsonOrNotFound(API_PATHS.reports.byId(id),{signal}); return value === null ? null : parseReportDetail(value); },
  create: async (input: ReportWriteInput, signal?: AbortSignal) => parseReportDetail(await requestInternalJson(API_PATHS.reports.list,{method:"POST",body:json(input),signal})),
  update: async (id: string,input: ReportUpdateInput,signal?: AbortSignal) => parseReportDetail(await requestInternalJson(API_PATHS.reports.byId(id),{method:"PATCH",body:json(input),signal})),
  submit: async (id: string,rowVersion: string,signal?: AbortSignal) => parseReportDetail(await requestInternalJson(API_PATHS.reports.submit(id),{method:"POST",body:json({rowVersion}),signal})),
  review: async (id: string,input: ReportReviewInput,signal?: AbortSignal) => parseReportDetail(await requestInternalJson(API_PATHS.reports.review(id),{method:"POST",body:json(input),signal})),
  upload: async (id: string,rowVersion: string,file: File,signal?: AbortSignal) => { const form = new FormData(); form.append("file",withBackendContentType(file)); form.append("rowVersion",rowVersion); return parseReportDetail(await requestInternalJson(API_PATHS.reports.attachments(id),{method:"POST",body:form,signal})); },
  download: async (reportId: string,attachmentId: string,signal?: AbortSignal) => { const {blob,headers}=await requestInternalBlob(API_PATHS.reports.attachment(reportId,attachmentId),{signal}); return {blob,fileName:fileName(headers.get("content-disposition"))}; },
} as const;
