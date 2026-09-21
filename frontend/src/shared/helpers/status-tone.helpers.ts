import type { BadgeTone } from "@/shared/components/ui/Badge";

const TEAL_STATUSES = new Set([
  "Done",
  "Completed",
  "Paid",
  "Active",
  "In Progress",
  "Live",
]);
const AMBER_STATUSES = new Set(["Medium", "In development"]);

/** Maps a status or priority label to the Badge tone used across features. */
export function statusTone(status: string): BadgeTone {
  if (status === "Delayed" || status === "High") return "red";
  if (TEAL_STATUSES.has(status)) return "teal";
  if (AMBER_STATUSES.has(status)) return "amber";
  return "slate";
}
