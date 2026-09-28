import { FiCalendar, FiChevronRight, FiUser } from "react-icons/fi";
import type { ProjectSummary } from "@/shared/lib/api";
import { seededDepartmentLabel } from "@/shared/components/data-panels/departments";
import {
  STATE_LABEL,
  STATE_STYLE,
  formatProjectRange,
  projectState,
  projectTiming,
} from "./projects.utils";

export function ProjectProgress({
  progress,
  barClass,
  label,
}: {
  progress: number;
  barClass: string;
  label: string;
}) {
  return (
    <div
      role="progressbar"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={progress}
      className="h-1.5 overflow-hidden rounded-full bg-asquare-muted"
    >
      <div
        className={`h-full rounded-full transition-[width] duration-500 motion-reduce:transition-none ${barClass}`}
        style={{ width: `${progress}%` }}
      />
    </div>
  );
}

export function ProjectCard({
  project,
  today,
  onOpen,
}: {
  project: ProjectSummary;
  today: Date;
  onOpen: () => void;
}) {
  const timing = projectTiming(project, today);
  const state = projectState(project);
  const style = STATE_STYLE[state];
  const inactive = state === "Cancelled" || state === "Archived";

  return (
    <button
      type="button"
      onClick={onOpen}
      className={`group relative flex w-full cursor-pointer flex-col overflow-hidden rounded-2xl border border-asquare-border bg-asquare-panel text-left shadow-card transition-[border-color,box-shadow] duration-200 hover:border-asquare-border-strong hover:shadow-lg focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary ${
        inactive ? "opacity-75" : ""
      }`}
    >
      <span aria-hidden className={`h-1 w-full ${style.bar}`} />

      <div className="flex flex-1 flex-col p-5">
        <div className="flex items-center justify-between gap-2">
          <span
            className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-[11px] font-semibold ${style.chip}`}
          >
            <span
              aria-hidden
              className={`h-1.5 w-1.5 rounded-full ${style.dot}`}
            />
            {STATE_LABEL[state]}
          </span>
          <span className="inline-flex items-center gap-1.5 text-[11px] font-semibold text-muted">
            <FiUser aria-hidden />
            {project.owner.name}
          </span>
        </div>

        <h3 className="mt-4 line-clamp-2 text-base font-semibold leading-snug text-primary">
          {project.name}
        </h3>
        <p className="mt-1 truncate text-xs text-muted">
          {project.departmentId
            ? seededDepartmentLabel(project.departmentId)
            : "Company-wide"}
        </p>

        <div className="mt-auto pt-5">
          <div className="flex items-center gap-2 text-xs text-muted">
            <FiCalendar aria-hidden className="shrink-0" />
            <span className="truncate">{formatProjectRange(project)}</span>
          </div>

          <div className="mt-3">
            <ProjectProgress
              progress={timing.progress}
              barClass={style.bar}
              label={`${project.name} timeline elapsed`}
            />
            <div className="mt-1.5 flex items-center justify-between text-[11px]">
              <span className="text-subtle">
                {timing.totalDays > 0
                  ? `${timing.totalDays} day${timing.totalDays === 1 ? "" : "s"}`
                  : "-"}
              </span>
              <span
                className={`font-semibold ${state === "Active" ? style.text : "text-muted"}`}
              >
                {timing.label}
              </span>
            </div>
          </div>
        </div>
      </div>

      <span className="flex items-center justify-between border-t border-asquare-border px-5 py-2.5 text-xs font-semibold text-muted transition-colors duration-200 group-hover:text-primary">
        View details
        <FiChevronRight
          aria-hidden
          className="transition-transform duration-200 group-hover:translate-x-0.5 motion-reduce:transition-none"
        />
      </span>
    </button>
  );
}

export function ProjectCardSkeleton() {
  return (
    <div
      aria-hidden
      className="overflow-hidden rounded-2xl border border-asquare-border bg-asquare-panel shadow-card motion-safe:animate-pulse"
    >
      <div className="h-1 bg-asquare-muted" />
      <div className="space-y-3 p-5">
        <div className="flex justify-between">
          <div className="h-5 w-24 rounded-full bg-asquare-muted" />
          <div className="h-4 w-20 rounded bg-asquare-muted" />
        </div>
        <div className="h-5 w-3/4 rounded bg-asquare-muted" />
        <div className="h-3 w-1/3 rounded bg-asquare-muted" />
        <div className="pt-6">
          <div className="h-3 w-2/3 rounded bg-asquare-muted" />
          <div className="mt-3 h-1.5 rounded-full bg-asquare-muted" />
        </div>
      </div>
      <div className="h-10 border-t border-asquare-border" />
    </div>
  );
}
