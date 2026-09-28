import { useMemo } from "react";
import type { ProjectSummary } from "@/shared/lib/api";
import {
  STATE_LABEL,
  STATE_STYLE,
  formatProjectRange,
  projectRange,
  projectState,
  startOfDay,
} from "./projects.utils";

const MAX_ROWS = 10;
const MAX_TICKS = 8;
const DAY_MS = 86_400_000;

const dayDiff = (a: Date, b: Date) =>
  Math.round((b.getTime() - a.getTime()) / DAY_MS);

/** A shared time axis for the visible projects, so overlaps and gaps read at a glance. */
export function ProjectRoadmap({
  projects,
  today,
  onOpen,
}: {
  projects: ProjectSummary[];
  today: Date;
  onOpen: (project: ProjectSummary) => void;
}) {
  const layout = useMemo(() => {
    const rows = projects
      .map((project) => ({ project, range: projectRange(project) }))
      .filter(
        (
          row,
        ): row is {
          project: ProjectSummary;
          range: { start: Date; end: Date };
        } => row.range !== null,
      )
      .sort((a, b) => a.range.start.getTime() - b.range.start.getTime())
      .slice(0, MAX_ROWS);
    if (rows.length === 0) return null;

    const first = new Date(
      Math.min(...rows.map((row) => row.range.start.getTime())),
    );
    const last = new Date(
      Math.max(...rows.map((row) => row.range.end.getTime())),
    );
    const now = startOfDay(today);
    // Keep today on the axis when it is close, so "where are we" is visible without stretching the range for old projects.
    const axisStart = now < first && dayDiff(now, first) <= 30 ? now : first;
    const axisEnd = now > last && dayDiff(last, now) <= 30 ? now : last;
    const span = dayDiff(axisStart, axisEnd) + 1;
    const pct = (date: Date) => (dayDiff(axisStart, date) / span) * 100;

    const months: Date[] = [];
    for (
      let cursor = new Date(
        axisStart.getFullYear(),
        axisStart.getMonth() + (axisStart.getDate() === 1 ? 0 : 1),
        1,
      );
      cursor <= axisEnd;
      cursor = new Date(cursor.getFullYear(), cursor.getMonth() + 1, 1)
    ) {
      months.push(cursor);
    }
    const step = Math.max(1, Math.ceil(months.length / MAX_TICKS));
    const ticks = months
      .filter((_, index) => index % step === 0)
      .map((date) => ({ date, left: pct(date) }));

    const todayLeft =
      now >= axisStart && now <= axisEnd ? pct(now) + 50 / span : null;

    return {
      rows: rows.map(({ project, range }) => ({
        project,
        left: pct(range.start),
        width: Math.max(
          ((dayDiff(range.start, range.end) + 1) / span) * 100,
          1.2,
        ),
      })),
      ticks,
      todayLeft,
      total: projects.length,
    };
  }, [projects, today]);

  if (!layout) return null;

  return (
    <div className="p-4 sm:p-5">
      <div className="grid grid-cols-[7rem_1fr] gap-x-3 sm:grid-cols-[13rem_1fr]">
        <div />
        <div className="relative h-6 border-b border-asquare-border text-[11px] text-subtle">
          {layout.ticks.map((tick) => (
            <span
              key={tick.date.toISOString()}
              className="absolute top-0 -translate-x-1/2 whitespace-nowrap"
              style={{ left: `${tick.left}%` }}
            >
              {tick.date.toLocaleDateString("en-US", {
                month: "short",
                ...(tick.date.getMonth() === 0 ? { year: "2-digit" } : {}),
              })}
            </span>
          ))}
        </div>

        {layout.rows.map(({ project, left, width }) => {
          const state = projectState(project);
          return (
            <RoadmapRow
              key={project.id}
              project={project}
              stateLabel={STATE_LABEL[state]}
              barClass={STATE_STYLE[state].bar}
              left={left}
              width={width}
              todayLeft={layout.todayLeft}
              ticks={layout.ticks.map((tick) => tick.left)}
              onOpen={() => onOpen(project)}
            />
          );
        })}
      </div>

      <p className="mt-3 flex flex-wrap items-center gap-x-4 gap-y-1 text-[11px] text-subtle">
        {layout.todayLeft !== null && (
          <span className="inline-flex items-center gap-1.5">
            <span aria-hidden className="h-3 w-px bg-asquare-destructive" />{" "}
            Today
          </span>
        )}
        {layout.total > MAX_ROWS && (
          <span>
            Showing the first {MAX_ROWS} of {layout.total} by start date
          </span>
        )}
      </p>
    </div>
  );
}

function RoadmapRow({
  project,
  stateLabel,
  barClass,
  left,
  width,
  todayLeft,
  ticks,
  onOpen,
}: {
  project: ProjectSummary;
  stateLabel: string;
  barClass: string;
  left: number;
  width: number;
  todayLeft: number | null;
  ticks: number[];
  onOpen: () => void;
}) {
  return (
    <>
      <button
        type="button"
        onClick={onOpen}
        className="cursor-pointer truncate py-2 text-left text-xs font-medium text-primary transition-colors duration-200 hover:text-asquare-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary"
      >
        {project.name}
      </button>
      <div className="relative h-9 border-b border-asquare-border/40">
        {ticks.map((tick) => (
          <span
            key={tick}
            aria-hidden
            className="absolute inset-y-0 w-px bg-asquare-border/30"
            style={{ left: `${tick}%` }}
          />
        ))}
        {todayLeft !== null && (
          <span
            aria-hidden
            className="absolute inset-y-0 z-10 w-px bg-asquare-destructive"
            style={{ left: `${todayLeft}%` }}
          />
        )}
        <button
          type="button"
          onClick={onOpen}
          title={`${project.name} - ${stateLabel} - ${formatProjectRange(project)}`}
          aria-label={`${project.name}, ${stateLabel}, ${formatProjectRange(project)}`}
          className={`absolute top-1/2 h-4 min-w-2 -translate-y-1/2 cursor-pointer rounded-full transition-opacity duration-200 hover:opacity-80 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary focus-visible:ring-offset-2 ${barClass}`}
          style={{ left: `${left}%`, width: `${width}%` }}
        />
      </div>
    </>
  );
}
