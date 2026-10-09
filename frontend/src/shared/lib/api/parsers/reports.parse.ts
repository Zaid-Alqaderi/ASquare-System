import { requireArray, requireBoolean, requireGuid, requireNullableString, requireNumber, requireString } from "../guards";
import { parseNullable, requireObject, requireOneOf } from "./parse.helpers";
import { REPORT_STATUSES, type ReportAttachment, type ReportCapabilities, type ReportDetail, type ReportListResult, type ReportRecipient, type ReportSummary } from "../types/reports.types";

const nullableDate = (value: unknown, name: string) => requireNullableString(value, name);
export function parseReportCapabilities(value: unknown): ReportCapabilities {
  const r = requireObject(value, "Report capabilities");
  return { canCreate: requireBoolean(r.canCreate, "canCreate"), canSubmit: requireBoolean(r.canSubmit, "canSubmit"), canReview: requireBoolean(r.canReview, "canReview") };
}
function summary(value: unknown): ReportSummary {
  const r = requireObject(value, "Report");
  return { id: requireGuid(r.id,"id"), authorEmployeeId: requireGuid(r.authorEmployeeId,"authorEmployeeId"), title: requireString(r.title,"title"), status: requireOneOf(r.status, REPORT_STATUSES,"status"), submissionNumber: requireNumber(r.submissionNumber,"submissionNumber"), createdAt: requireString(r.createdAt,"createdAt"), updatedAt: requireString(r.updatedAt,"updatedAt"), submittedAt: nullableDate(r.submittedAt,"submittedAt"), completedAt: nullableDate(r.completedAt,"completedAt"), rowVersion: requireGuid(r.rowVersion,"rowVersion"), attachmentCount: requireNumber(r.attachmentCount,"attachmentCount"), pendingReviewCount: requireNumber(r.pendingReviewCount,"pendingReviewCount"), latestReturnComment: requireNullableString(r.latestReturnComment,"latestReturnComment"), viewerDecision: parseNullable(r.viewerDecision, (v) => requireOneOf(v, ["Pending","Approved","Returned"] as const, "viewerDecision")) };
}
function recipient(value: unknown): ReportRecipient {
  const r = requireObject(value,"Report recipient");
  return { id: requireGuid(r.id,"recipient.id"), submissionNumber: requireNumber(r.submissionNumber,"submissionNumber"), reviewerEmployeeId: requireGuid(r.reviewerEmployeeId,"reviewerEmployeeId"), reviewerDisplayName: requireString(r.reviewerDisplayName,"reviewerDisplayName"), reviewerInitials: requireNullableString(r.reviewerInitials,"reviewerInitials"), recipientKind: requireString(r.recipientKind,"recipientKind"), decision: requireOneOf(r.decision,["Pending","Approved","Returned"] as const,"decision"), comment: requireNullableString(r.comment,"comment"), assignedAt: requireString(r.assignedAt,"assignedAt"), reviewedAt: nullableDate(r.reviewedAt,"reviewedAt") };
}
function attachment(value: unknown): ReportAttachment {
  const r = requireObject(value,"Report attachment");
  return { id: requireGuid(r.id,"attachment.id"), originalFileName: requireString(r.originalFileName,"originalFileName"), contentType: requireString(r.contentType,"contentType"), sizeBytes: requireNumber(r.sizeBytes,"sizeBytes"), uploadedAt: requireString(r.uploadedAt,"uploadedAt"), uploadedByEmployeeId: requireGuid(r.uploadedByEmployeeId,"uploadedByEmployeeId") };
}
export function parseReportDetail(value: unknown): ReportDetail {
  const r = requireObject(value,"Report");
  const returned = requireArray(r.recipients,"recipients").map(recipient).filter((item) => item.decision === "Returned" && item.comment !== null).sort((a,b) => (b.reviewedAt ?? "").localeCompare(a.reviewedAt ?? ""));
  const base = summary({ ...r, attachmentCount: requireArray(r.attachments,"attachments").length, pendingReviewCount: requireArray(r.recipients,"recipients").filter((x) => requireObject(x,"recipient").decision === "Pending").length, latestReturnComment: returned[0]?.comment ?? null });
  return { ...base, body: requireString(r.body,"body"), recipients: requireArray(r.recipients,"recipients").map(recipient), attachments: requireArray(r.attachments,"attachments").map(attachment) };
}
export function parseReportList(value: unknown): ReportListResult {
  const r = requireObject(value,"Report list");
  return { items: requireArray(r.items,"items").map(summary), page: requireNumber(r.page,"page"), pageSize: requireNumber(r.pageSize,"pageSize"), totalCount: requireNumber(r.totalCount,"totalCount") };
}
