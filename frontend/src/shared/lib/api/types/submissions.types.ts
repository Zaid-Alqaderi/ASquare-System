/** Service requests submitted through the public website, reviewed by employees (Website Submissions module). */

export const SERVICE_REQUEST_STATUSES = [
  "Submitted",
  "Assigned",
  "InReview",
  "NeedsInformation",
  "Accepted",
  "Rejected",
  "Closed",
] as const;
export type ServiceRequestStatus = (typeof SERVICE_REQUEST_STATUSES)[number];

export const SUBMISSION_SCAN_STATUSES = [
  "PendingScan",
  "Clean",
  "SecurityRejected",
  "ScanFailed",
] as const;
export type SubmissionScanStatus = (typeof SUBMISSION_SCAN_STATUSES)[number];

export interface SubmissionFile {
  id: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  scanStatus: SubmissionScanStatus;
  uploadedAt: string;
}

export interface SubmissionStatusHistoryEntry {
  id: string;
  previousStatus: string | null;
  newStatus: string;
  changedAt: string;
  reviewerSubject: string;
  reviewerDisplayName: string | null;
  reason: string | null;
}

export interface ServiceRequestListItem {
  id: string;
  referenceCode: string;
  requesterName: string;
  email: string;
  organization: string | null;
  requestTitle: string;
  departmentId: string;
  serviceId: string | null;
  status: ServiceRequestStatus;
  createdAt: string;
}

export interface ServiceRequestDetail {
  id: string;
  referenceCode: string;
  departmentId: string;
  serviceId: string | null;
  serviceTitle: string | null;
  requesterName: string;
  email: string;
  phone: string | null;
  organization: string | null;
  requestTitle: string;
  detailedDescription: string;
  preferredTimeline: string | null;
  budgetRange: string | null;
  status: ServiceRequestStatus;
  /** Optimistic-concurrency token; sent back as `expectedWorkflowVersion`. */
  workflowVersion: number;
  privacyConsentAt: string;
  privacyPolicyVersion: string;
  createdAt: string;
  attachments: SubmissionFile[];
  statusHistory: SubmissionStatusHistoryEntry[];
}

export interface ServiceRequestListQuery {
  page?: number;
  pageSize?: number;
  status?: ServiceRequestStatus | "";
  /** Inclusive, ISO instant. */
  from?: string;
  /** Exclusive, ISO instant. */
  to?: string;
  /** Narrows the list to one department; combined with (never a bypass of) the caller's own review scope. */
  departmentId?: string;
}

export interface ServiceRequestListResult {
  items: ServiceRequestListItem[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface ServiceRequestStatusInput {
  status: ServiceRequestStatus;
  reason: string;
  expectedWorkflowVersion: number;
}

export interface SubmissionFileDownload {
  blob: Blob;
  fileName: string | null;
}

export const CAREER_APPLICATION_STATUSES = [
  "Submitted",
  "UnderReview",
  "Shortlisted",
  "Accepted",
  "Rejected",
] as const;
export type CareerApplicationStatus =
  (typeof CAREER_APPLICATION_STATUSES)[number];

export interface CareerApplicationListItem {
  id: string;
  referenceCode: string;
  applicantName: string;
  email: string;
  opportunityId: string;
  opportunityTitle: string | null;
  status: CareerApplicationStatus;
  createdAt: string;
}

export interface CareerApplicationDetail {
  id: string;
  referenceCode: string;
  opportunityId: string;
  opportunityTitle: string | null;
  opportunitySlug: string | null;
  applicantName: string;
  email: string;
  phone: string | null;
  coverNote: string | null;
  status: CareerApplicationStatus;
  /** Optimistic-concurrency token; sent back as `expectedWorkflowVersion`. */
  workflowVersion: number;
  privacyConsentAt: string;
  privacyPolicyVersion: string;
  createdAt: string;
  cv: SubmissionFile | null;
  statusHistory: SubmissionStatusHistoryEntry[];
}

export interface CareerApplicationListQuery {
  page?: number;
  pageSize?: number;
  status?: CareerApplicationStatus | "";
  /** Inclusive, ISO instant. */
  from?: string;
  /** Exclusive, ISO instant. */
  to?: string;
  /** Narrows the list to applications against opportunities owned by one department. */
  departmentId?: string;
}

export interface CareerApplicationListResult {
  items: CareerApplicationListItem[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CareerApplicationStatusInput {
  status: CareerApplicationStatus;
  reason: string;
  expectedWorkflowVersion: number;
}
