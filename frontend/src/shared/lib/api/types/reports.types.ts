export const REPORT_STATUSES = ["Draft", "Submitted", "Returned", "Approved"] as const;
export type ReportStatus = (typeof REPORT_STATUSES)[number];
export type ReportView = "mine" | "inbox";

export interface ReportCapabilities { canCreate: boolean; canSubmit: boolean; canReview: boolean }
export interface ReportRecipient {
  id: string; submissionNumber: number; reviewerEmployeeId: string; reviewerDisplayName: string; reviewerInitials: string | null;
  recipientKind: string; decision: "Pending" | "Approved" | "Returned";
  comment: string | null; assignedAt: string; reviewedAt: string | null;
}
export interface ReportAttachment {
  id: string; originalFileName: string; contentType: string; sizeBytes: number; uploadedAt: string; uploadedByEmployeeId: string;
}
export interface ReportSummary {
  id: string; authorEmployeeId: string; title: string; status: ReportStatus; submissionNumber: number;
  createdAt: string; updatedAt: string; submittedAt: string | null; completedAt: string | null;
  rowVersion: string; attachmentCount: number; pendingReviewCount: number; latestReturnComment: string | null;
  /** The caller's own recipient decision for the report's current submission; null if they aren't a recipient of it. */
  viewerDecision: "Pending" | "Approved" | "Returned" | null;
}
export interface ReportDetail extends Omit<ReportSummary, "attachmentCount" | "pendingReviewCount"> {
  body: string; recipients: ReportRecipient[]; attachments: ReportAttachment[];
}
export interface ReportListResult { items: ReportSummary[]; page: number; pageSize: number; totalCount: number }
export interface ReportListQuery { view?: ReportView; status?: ReportStatus; page?: number; pageSize?: number }
export interface ReportWriteInput { title: string; body: string }
export interface ReportUpdateInput extends ReportWriteInput { rowVersion: string }
export interface ReportReviewInput { rowVersion: string; decision: "Approved" | "Returned"; comment?: string | null }
export interface ReportAttachmentDownload { blob: Blob; fileName: string | null }
