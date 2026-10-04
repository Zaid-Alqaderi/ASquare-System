import type {
  CareerApplicationStatus,
  SubmissionScanStatus,
} from "@/shared/lib/api";

type Tone = "slate" | "teal" | "amber" | "red" | "violet" | "green";

export const statusLabel: Record<CareerApplicationStatus, string> = {
  Submitted: "Submitted",
  UnderReview: "Under review",
  Shortlisted: "Shortlisted",
  Accepted: "Accepted",
  Rejected: "Rejected",
};

export const statusTone: Record<CareerApplicationStatus, Tone> = {
  Submitted: "amber",
  UnderReview: "teal",
  Shortlisted: "violet",
  Accepted: "green",
  Rejected: "red",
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
  statusLabel[status as CareerApplicationStatus] ?? status;
