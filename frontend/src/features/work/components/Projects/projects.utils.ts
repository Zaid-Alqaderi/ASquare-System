import type { BadgeTone } from "@/shared/components/ui";
import { PROJECT_STATUS_LABEL, PROJECT_STATUS_TONE } from "@/features/projects";
import type { ProjectStatus, ProjectSummary } from "@/shared/lib/api";
import { parseDayKey } from "@/features/calendar/components/Calendar/calendar.utils";

// D-041: this list now reads real internal.projects rows (the schema-backed Projects module), not
// calendar_entries with entry_type = 'Project'. Timing/progress is still computed from start/end dates alone,
// since those are real Project fields too; "state" is now the project's own status, with Archived overriding it.

/** Where a project sits relative to today, judged from its dates alone (independent of `status`). */
export type ProjectPhase = "InProgress" | "Upcoming" | "Ended";

/** What the card shows: `status` (Planning/Active/OnHold/Completed/Cancelled), or Archived once `archivedAt` is set. */
export type ProjectState = ProjectStatus | "Archived";

export interface ProjectTiming {
  phase: ProjectPhase;
  /** Inclusive day count, start and end day both count. */
  totalDays: number;
  elapsedDays: number;
  /** 0-100 */
  progress: number;
  /** Short human summary, e.g. "12 days left". */
  label: string;
}

const DAY_MS = 86_400_000;

/** Whole days from a to b; Math.round absorbs the 23/25-hour days around DST changes. */
const dayDiff = (a: Date, b: Date) =>
  Math.round((b.getTime() - a.getTime()) / DAY_MS);

const plural = (count: number, word: string) =>
  `${count} ${word}${count === 1 ? "" : "s"}`;

export const startOfDay = (date: Date) =>
  new Date(date.getFullYear(), date.getMonth(), date.getDate());

export function projectRange(
  project: ProjectSummary,
): { start: Date; end: Date } | null {
  if (!project.startDate) return null;
  const start = parseDayKey(project.startDate);
  const end = parseDayKey(project.endDate ?? project.startDate);
  return { start, end: end < start ? start : end };
}

export function formatProjectRange(project: ProjectSummary): string {
  if (!project.startDate) return "No dates set";
  const range = projectRange(project);
  if (!range) return "No dates set";
  const start = project.startDate;
  const end = project.endDate ?? project.startDate;
  return start === end
    ? formatDayKey(start)
    : `${formatDayKey(start)} – ${formatDayKey(end)}`;
}

function formatDayKey(value: string): string {
  const [year, month, day] = value.split("-").map(Number);
  if (!year || !month || !day) return value;
  return new Date(year, month - 1, day).toLocaleDateString("en-US", {
    month: "short",
    day: "numeric",
    year: "numeric",
  });
}

export function projectTiming(
  project: ProjectSummary,
  today: Date,
): ProjectTiming {
  const range = projectRange(project);
  if (!range)
    return {
      phase: "Upcoming",
      totalDays: 0,
      elapsedDays: 0,
      progress: 0,
      label: "No dates set",
    };

  const now = startOfDay(today);
  const totalDays = dayDiff(range.start, range.end) + 1;

  if (now < range.start) {
    const until = dayDiff(now, range.start);
    return {
      phase: "Upcoming",
      totalDays,
      elapsedDays: 0,
      progress: 0,
      label:
        until === 1 ? "Starts tomorrow" : `Starts in ${plural(until, "day")}`,
    };
  }

  if (now > range.end) {
    const since = dayDiff(range.end, now);
    return {
      phase: "Ended",
      totalDays,
      elapsedDays: totalDays,
      progress: 100,
      label:
        since === 1 ? "Ended yesterday" : `Ended ${plural(since, "day")} ago`,
    };
  }

  const elapsedDays = dayDiff(range.start, now) + 1;
  const left = dayDiff(now, range.end);
  return {
    phase: "InProgress",
    totalDays,
    elapsedDays,
    progress: Math.round((elapsedDays / totalDays) * 100),
    label: left === 0 ? "Ends today" : `${plural(left, "day")} left`,
  };
}

/** Archived always wins over the lifecycle status — it is the more final fact. */
export function projectState(project: ProjectSummary): ProjectState {
  return project.archivedAt ? "Archived" : project.status;
}

export const STATE_LABEL: Record<ProjectState, string> = {
  ...PROJECT_STATUS_LABEL,
  Archived: "Archived",
};

const TONE_STYLE: Record<
  BadgeTone,
  { bar: string; dot: string; text: string; chip: string }
> = {
  slate: {
    bar: "bg-subtle",
    dot: "bg-subtle",
    text: "text-muted",
    chip: "bg-asquare-muted text-muted",
  },
  teal: {
    bar: "bg-asquare-primary",
    dot: "bg-asquare-primary",
    text: "text-asquare-primary",
    chip: "bg-asquare-primary/10 text-asquare-primary",
  },
  amber: {
    bar: "bg-asquare-warning",
    dot: "bg-asquare-warning",
    text: "text-asquare-warning",
    chip: "bg-asquare-warning/15 text-asquare-warning",
  },
  red: {
    bar: "bg-asquare-destructive",
    dot: "bg-asquare-destructive",
    text: "text-asquare-destructive",
    chip: "bg-asquare-destructive/10 text-asquare-destructive",
  },
  violet: {
    bar: "bg-asquare-accent",
    dot: "bg-asquare-accent",
    text: "text-asquare-accent",
    chip: "bg-asquare-muted text-asquare-accent",
  },
  green: {
    bar: "bg-asquare-success",
    dot: "bg-asquare-success",
    text: "text-asquare-success",
    chip: "bg-asquare-success/10 text-asquare-success",
  },
};

/** Same color language as the shared `Badge` tones, so a project's state chip matches everywhere it appears
 * (this list, the roadmap and the `/projects/[id]` header). */
export const STATE_STYLE: Record<
  ProjectState,
  { bar: string; dot: string; text: string; chip: string }
> = {
  Planning: TONE_STYLE[PROJECT_STATUS_TONE.Planning],
  Active: TONE_STYLE[PROJECT_STATUS_TONE.Active],
  OnHold: TONE_STYLE[PROJECT_STATUS_TONE.OnHold],
  Completed: TONE_STYLE[PROJECT_STATUS_TONE.Completed],
  Cancelled: TONE_STYLE[PROJECT_STATUS_TONE.Cancelled],
  Archived: TONE_STYLE.slate,
};

export const SORTS = [
  { value: "start", label: "Start date" },
  { value: "end", label: "End date" },
  { value: "name", label: "Name (A-Z)" },
] as const;
export type ProjectSort = (typeof SORTS)[number]["value"];

export function compareProjects(sort: ProjectSort) {
  return (a: ProjectSummary, b: ProjectSummary) => {
    if (sort === "name") return a.name.localeCompare(b.name);
    const key = sort === "end" ? "endDate" : "startDate";
    const left = a[key] ?? a.startDate ?? "";
    const right = b[key] ?? b.startDate ?? "";
    return left.localeCompare(right) || a.name.localeCompare(b.name);
  };
}
