import {
  requireArray,
  requireBoolean,
  requireGuid,
  requireNullableGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards/api.guards";
import {
  LEAVE_APPROVAL_DECISIONS,
  LEAVE_APPROVAL_STAGES,
  LEAVE_STATUSES,
  LEAVE_TYPES,
} from "../types/leave.types";
import type {
  LeaveApprovalStep,
  LeaveAvailabilityEntry,
  LeaveAvailabilityResult,
  LeaveListResult,
  LeaveRequestDetail,
  LeaveRequestSummary,
} from "../types/leave.types";
import { requireObject, requireOneOf } from "./parse.helpers";

function parseApprovalStep(value: unknown): LeaveApprovalStep {
  const record = requireObject(value, "Leave approval step");
  return {
    id: requireGuid(record.id, "id"),
    stageOrder: requireNumber(record.stageOrder, "stageOrder"),
    stage: requireOneOf(record.stage, LEAVE_APPROVAL_STAGES, "stage"),
    decision: requireOneOf(record.decision, LEAVE_APPROVAL_DECISIONS, "decision"),
    decidedByEmployeeId: requireNullableGuid(
      record.decidedByEmployeeId,
      "decidedByEmployeeId",
    ),
    decidedAt: requireNullableString(record.decidedAt, "decidedAt"),
    comment: requireNullableString(record.comment, "comment"),
  };
}

export function parseLeaveSummary(value: unknown): LeaveRequestSummary {
  const record = requireObject(value, "Leave request");
  return {
    id: requireGuid(record.id, "id"),
    employeeId: requireGuid(record.employeeId, "employeeId"),
    departmentId: requireNullableGuid(record.departmentId, "departmentId"),
    leaveType: requireOneOf(record.leaveType, LEAVE_TYPES, "leaveType"),
    startDate: requireString(record.startDate, "startDate"),
    endDate: requireString(record.endDate, "endDate"),
    status: requireOneOf(record.status, LEAVE_STATUSES, "status"),
    createdAt: requireString(record.createdAt, "createdAt"),
  };
}

export function parseLeaveListResult(payload: unknown): LeaveListResult {
  const record = requireObject(payload, "Leave list");
  return {
    items: requireArray(record.items, "items").map(parseLeaveSummary),
    page: requireNumber(record.page, "page"),
    pageSize: requireNumber(record.pageSize, "pageSize"),
    totalCount: requireNumber(record.totalCount, "totalCount"),
  };
}

export function parseLeaveDetail(value: unknown): LeaveRequestDetail {
  const record = requireObject(value, "Leave request");
  return {
    ...parseLeaveSummary(value),
    reason: requireNullableString(record.reason, "reason"),
    updatedAt: requireString(record.updatedAt, "updatedAt"),
    cancelledAt: requireNullableString(record.cancelledAt, "cancelledAt"),
    cancelledByEmployeeId: requireNullableGuid(
      record.cancelledByEmployeeId,
      "cancelledByEmployeeId",
    ),
    rowVersion: requireGuid(record.rowVersion, "rowVersion"),
    approvalSteps: requireArray(record.approvalSteps, "approvalSteps").map(
      parseApprovalStep,
    ),
    canResubmit: requireBoolean(record.canResubmit, "canResubmit"),
    canCancel: requireBoolean(record.canCancel, "canCancel"),
    canDecide: requireBoolean(record.canDecide, "canDecide"),
  };
}

function parseAvailabilityEntry(value: unknown): LeaveAvailabilityEntry {
  const record = requireObject(value, "Leave availability entry");
  return {
    employeeId: requireGuid(record.employeeId, "employeeId"),
    isOnLeave: requireBoolean(record.isOnLeave, "isOnLeave"),
    leaveEndDate: requireNullableString(record.leaveEndDate, "leaveEndDate"),
  };
}

export function parseLeaveAvailabilityResult(
  payload: unknown,
): LeaveAvailabilityResult {
  const record = requireObject(payload, "Leave availability");
  return {
    entries: requireArray(record.entries, "entries").map(
      parseAvailabilityEntry,
    ),
  };
}
