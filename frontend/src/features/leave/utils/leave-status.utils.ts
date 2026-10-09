import type { BadgeTone } from "@/shared/components/ui";
import type {
  LeaveApprovalDecision,
  LeaveApprovalStage,
  LeaveStatus,
} from "@/shared/lib/api";

export const LEAVE_STATUS_LABEL: Record<LeaveStatus, string> = {
  PendingHod: "Pending HOD",
  PendingAdministration: "Pending Administration",
  PendingCeo: "Pending CEO",
  Approved: "Approved",
  Rejected: "Rejected",
  ChangesRequested: "Changes requested",
  Cancelled: "Cancelled",
};

export const LEAVE_STATUS_TONE: Record<LeaveStatus, BadgeTone> = {
  PendingHod: "amber",
  PendingAdministration: "amber",
  PendingCeo: "amber",
  Approved: "green",
  Rejected: "red",
  ChangesRequested: "violet",
  Cancelled: "slate",
};

export const LEAVE_STAGE_LABEL: Record<LeaveApprovalStage, string> = {
  HOD: "Head of Department",
  Administration: "Administration",
  CEO: "CEO",
};

export const LEAVE_DECISION_LABEL: Record<LeaveApprovalDecision, string> = {
  Pending: "Waiting",
  Approved: "Approved",
  Rejected: "Rejected",
  ChangesRequested: "Changes requested",
  Skipped: "Skipped",
};

export const LEAVE_DECISION_TONE: Record<LeaveApprovalDecision, BadgeTone> = {
  Pending: "slate",
  Approved: "green",
  Rejected: "red",
  ChangesRequested: "violet",
  Skipped: "slate",
};
