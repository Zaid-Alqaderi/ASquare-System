export const LEAVE_TYPES = ["Annual", "Sick", "Unpaid", "Other"] as const;
export type LeaveType = (typeof LEAVE_TYPES)[number];

export const LEAVE_STATUSES = [
  "PendingHod",
  "PendingAdministration",
  "PendingCeo",
  "Approved",
  "Rejected",
  "ChangesRequested",
  "Cancelled",
] as const;
export type LeaveStatus = (typeof LEAVE_STATUSES)[number];

export const LEAVE_APPROVAL_STAGES = ["HOD", "Administration", "CEO"] as const;
export type LeaveApprovalStage = (typeof LEAVE_APPROVAL_STAGES)[number];

export const LEAVE_APPROVAL_DECISIONS = [
  "Pending",
  "Approved",
  "Rejected",
  "ChangesRequested",
  "Skipped",
] as const;
export type LeaveApprovalDecision = (typeof LEAVE_APPROVAL_DECISIONS)[number];

export type LeaveApprovalStep = {
  id: string;
  stageOrder: number;
  stage: LeaveApprovalStage;
  decision: LeaveApprovalDecision;
  decidedByEmployeeId: string | null;
  decidedAt: string | null;
  comment: string | null;
};

export type LeaveRequestSummary = {
  id: string;
  employeeId: string;
  /** Null for a HOD or Administration submitter — their leave routes straight to the CEO, no department needed. */
  departmentId: string | null;
  leaveType: LeaveType;
  startDate: string;
  endDate: string;
  status: LeaveStatus;
  createdAt: string;
};

export type LeaveRequestDetail = LeaveRequestSummary & {
  reason: string | null;
  updatedAt: string;
  cancelledAt: string | null;
  cancelledByEmployeeId: string | null;
  rowVersion: string;
  approvalSteps: LeaveApprovalStep[];
  canResubmit: boolean;
  canCancel: boolean;
  canDecide: boolean;
};

export type LeaveListResult = {
  items: LeaveRequestSummary[];
  page: number;
  pageSize: number;
  totalCount: number;
};

export type LeaveListScope = "mine" | "pendingApproval" | "all";

export type LeaveListQuery = {
  scope?: LeaveListScope;
  page?: number;
  pageSize?: number;
};

export type LeaveCreateInput = {
  leaveType: LeaveType;
  startDate: string;
  endDate: string;
  reason?: string | null;
};

export type LeaveResubmitInput = LeaveCreateInput & { rowVersion: string };

export type LeaveDecisionAction = "Approved" | "Rejected" | "ChangesRequested";

export type LeaveDecisionInput = {
  rowVersion: string;
  decision: LeaveDecisionAction;
  comment?: string | null;
};

/** One employee's availability on one date (the reusable availability capability other modules consume). */
export type LeaveAvailabilityEntry = {
  employeeId: string;
  isOnLeave: boolean;
  leaveEndDate: string | null;
};

export type LeaveAvailabilityResult = {
  entries: LeaveAvailabilityEntry[];
};
