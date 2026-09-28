// Relative imports on purpose: this file is covered by the node test build, which does not resolve the "@/" alias.
import { humanize } from "../../../shared/components/data-panels/format";

/** Audit codes that read better than their mechanical spelling. Everything else is "PascalCase" -> "Pascal case". */
const LABELS: Record<string, string> = {
  SignInSucceeded: "Signed in",
  SessionFamilyRevoked: "Signed out",
  ProfileSelfUpdated: "Updated your profile",
};

export const activityLabel = (actionCode: string) =>
  LABELS[actionCode] ?? humanize(actionCode);

const MINUTE = 60_000;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;

/** "just now", "5 min ago", "3 h ago", "2 d ago"; older than a week falls back to a date. */
export function relativeTime(iso: string, now: Date): string {
  const then = new Date(iso);
  const elapsed = now.getTime() - then.getTime();
  if (Number.isNaN(elapsed)) return iso;
  if (elapsed < MINUTE) return "just now";
  if (elapsed < HOUR) return `${Math.floor(elapsed / MINUTE)} min ago`;
  if (elapsed < DAY) return `${Math.floor(elapsed / HOUR)} h ago`;
  if (elapsed < 7 * DAY) return `${Math.floor(elapsed / DAY)} d ago`;
  return then.toLocaleDateString("en-US", {
    year: "numeric",
    month: "short",
    day: "numeric",
  });
}
