import type {
  ServiceRequestStatus,
  SubmissionScanStatus,
} from "@/shared/lib/api";

type Tone = "slate" | "teal" | "amber" | "red" | "violet" | "green";

export const statusLabel: Record<ServiceRequestStatus, string> = {
  Submitted: "Submitted",
  Assigned: "Assigned",
  InReview: "In review",
  NeedsInformation: "Needs information",
  Accepted: "Accepted",
  Rejected: "Rejected",
  Closed: "Closed",
};

export const statusTone: Record<ServiceRequestStatus, Tone> = {
  Submitted: "amber",
  Assigned: "violet",
  InReview: "teal",
  NeedsInformation: "amber",
  Accepted: "green",
  Rejected: "red",
  Closed: "slate",
};

export const scanLabel: Record<SubmissionScanStatus, string> = {
  PendingScan: "Scan pending",
  Clean: "Clean",
  SecurityRejected: "Malware detected",
  ScanFailed: "Scan failed",
};

export const scanTone: Record<SubmissionScanStatus, Tone> = {
  PendingScan: "amber",
  Clean: "green",
  SecurityRejected: "red",
  ScanFailed: "red",
};

export const labelOfStatus = (status: string) =>
  statusLabel[status as ServiceRequestStatus] ?? status;
