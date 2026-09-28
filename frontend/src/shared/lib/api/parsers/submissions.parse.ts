import {
  requireArray,
  requireGuid,
  requireNullableGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import {
  CAREER_APPLICATION_STATUSES,
  SERVICE_REQUEST_STATUSES,
  SUBMISSION_SCAN_STATUSES,
} from "../types/submissions.types";
import type {
  CareerApplicationDetail,
  CareerApplicationListItem,
  CareerApplicationListResult,
  ServiceRequestDetail,
  ServiceRequestListItem,
  ServiceRequestListResult,
  SubmissionFile,
  SubmissionStatusHistoryEntry,
} from "../types/submissions.types";
import { requireObject, requireOneOf } from "./parse.helpers";

function parseFile(value: unknown): SubmissionFile {
  const record = requireObject(value, "Attachment");
  return {
    id: requireGuid(record.id, "attachment.id"),
    fileName: requireString(record.fileName, "attachment.fileName"),
    contentType: requireString(record.contentType, "attachment.contentType"),
    sizeBytes: requireNumber(record.sizeBytes, "attachment.sizeBytes"),
    scanStatus: requireOneOf(
      record.scanStatus,
      SUBMISSION_SCAN_STATUSES,
      "attachment.scanStatus",
    ),
    uploadedAt: requireString(record.uploadedAt, "attachment.uploadedAt"),
  };
}

function parseHistory(value: unknown): SubmissionStatusHistoryEntry {
  const record = requireObject(value, "Status history entry");
  return {
    id: requireGuid(record.id, "history.id"),
    previousStatus: requireNullableString(
      record.previousStatus,
      "history.previousStatus",
    ),
    newStatus: requireString(record.newStatus, "history.newStatus"),
    changedAt: requireString(record.changedAt, "history.changedAt"),
    reviewerSubject: requireString(
      record.reviewerSubject,
      "history.reviewerSubject",
    ),
    reviewerDisplayName: requireNullableString(
      record.reviewerDisplayName,
      "history.reviewerDisplayName",
    ),
    reason: requireNullableString(record.reason, "history.reason"),
  };
}

export function parseServiceRequestListItem(
  value: unknown,
): ServiceRequestListItem {
  const record = requireObject(value, "Service request");
  return {
    id: requireGuid(record.id, "id"),
    referenceCode: requireString(record.referenceCode, "referenceCode"),
    requesterName: requireString(record.requesterName, "requesterName"),
    email: requireString(record.email, "email"),
    organization: requireNullableString(record.organization, "organization"),
    requestTitle: requireString(record.requestTitle, "requestTitle"),
    departmentId: requireGuid(record.departmentId, "departmentId"),
    serviceId: requireNullableGuid(record.serviceId, "serviceId"),
    status: requireOneOf(record.status, SERVICE_REQUEST_STATUSES, "status"),
    createdAt: requireString(record.createdAt, "createdAt"),
  };
}

export function parseServiceRequestDetail(
  value: unknown,
): ServiceRequestDetail {
  const record = requireObject(value, "Service request");
  return {
    id: requireGuid(record.id, "id"),
    referenceCode: requireString(record.referenceCode, "referenceCode"),
    departmentId: requireGuid(record.departmentId, "departmentId"),
    serviceId: requireNullableGuid(record.serviceId, "serviceId"),
    serviceTitle: requireNullableString(record.serviceTitle, "serviceTitle"),
    requesterName: requireString(record.requesterName, "requesterName"),
    email: requireString(record.email, "email"),
    phone: requireNullableString(record.phone, "phone"),
    organization: requireNullableString(record.organization, "organization"),
    requestTitle: requireString(record.requestTitle, "requestTitle"),
    detailedDescription: requireString(
      record.detailedDescription,
      "detailedDescription",
    ),
    preferredTimeline: requireNullableString(
      record.preferredTimeline,
      "preferredTimeline",
    ),
    budgetRange: requireNullableString(record.budgetRange, "budgetRange"),
    status: requireOneOf(record.status, SERVICE_REQUEST_STATUSES, "status"),
    workflowVersion: requireNumber(record.workflowVersion, "workflowVersion"),
    privacyConsentAt: requireString(
      record.privacyConsentAt,
      "privacyConsentAt",
    ),
    privacyPolicyVersion: requireString(
      record.privacyPolicyVersion,
      "privacyPolicyVersion",
    ),
    createdAt: requireString(record.createdAt, "createdAt"),
    attachments: requireArray(record.attachments, "attachments").map(parseFile),
    statusHistory: requireArray(record.statusHistory, "statusHistory").map(
      parseHistory,
    ),
  };
}

export function parseServiceRequestListResult(
  payload: unknown,
): ServiceRequestListResult {
  const record = requireObject(payload, "Service request list");
  return {
    items: requireArray(record.items, "items").map(parseServiceRequestListItem),
    page: requireNumber(record.page, "page"),
    pageSize: requireNumber(record.pageSize, "pageSize"),
    totalCount: requireNumber(record.totalCount, "totalCount"),
  };
}

export function parseCareerApplicationListItem(
  value: unknown,
): CareerApplicationListItem {
  const record = requireObject(value, "Career application");
  return {
    id: requireGuid(record.id, "id"),
    referenceCode: requireString(record.referenceCode, "referenceCode"),
    applicantName: requireString(record.applicantName, "applicantName"),
    email: requireString(record.email, "email"),
    opportunityId: requireGuid(record.opportunityId, "opportunityId"),
    opportunityTitle: requireNullableString(
      record.opportunityTitle,
      "opportunityTitle",
    ),
    status: requireOneOf(record.status, CAREER_APPLICATION_STATUSES, "status"),
    createdAt: requireString(record.createdAt, "createdAt"),
  };
}

export function parseCareerApplicationDetail(
  value: unknown,
): CareerApplicationDetail {
  const record = requireObject(value, "Career application");
  return {
    id: requireGuid(record.id, "id"),
    referenceCode: requireString(record.referenceCode, "referenceCode"),
    opportunityId: requireGuid(record.opportunityId, "opportunityId"),
    opportunityTitle: requireNullableString(
      record.opportunityTitle,
      "opportunityTitle",
    ),
    opportunitySlug: requireNullableString(
      record.opportunitySlug,
      "opportunitySlug",
    ),
    applicantName: requireString(record.applicantName, "applicantName"),
    email: requireString(record.email, "email"),
    phone: requireNullableString(record.phone, "phone"),
    coverNote: requireNullableString(record.coverNote, "coverNote"),
    status: requireOneOf(record.status, CAREER_APPLICATION_STATUSES, "status"),
    workflowVersion: requireNumber(record.workflowVersion, "workflowVersion"),
    privacyConsentAt: requireString(
      record.privacyConsentAt,
      "privacyConsentAt",
    ),
    privacyPolicyVersion: requireString(
      record.privacyPolicyVersion,
      "privacyPolicyVersion",
    ),
    createdAt: requireString(record.createdAt, "createdAt"),
    cv: record.cv == null ? null : parseFile(record.cv),
    statusHistory: requireArray(record.statusHistory, "statusHistory").map(
      parseHistory,
    ),
  };
}

export function parseCareerApplicationListResult(
  payload: unknown,
): CareerApplicationListResult {
  const record = requireObject(payload, "Career application list");
  return {
    items: requireArray(record.items, "items").map(
      parseCareerApplicationListItem,
    ),
    page: requireNumber(record.page, "page"),
    pageSize: requireNumber(record.pageSize, "pageSize"),
    totalCount: requireNumber(record.totalCount, "totalCount"),
  };
}
