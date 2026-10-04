import Link from "next/link";
import { formatDateOnly } from "@/shared/components/data-panels/format";
import { seededDepartmentLabel } from "@/shared/components/data-panels/departments";
import type { CalendarEntryListItem } from "@/shared/lib/api";
import { PROFILE_PROJECTS_HREF } from "../../config";
import { PROFILE_CONTENT } from "../../content";

interface ProfileProjectsProps {
  projects: CalendarEntryListItem[];
  loading: boolean;
  failed: boolean;
  onNavigate?: () => void;
}

export default function ProfileProjects({
  projects,
  loading,
  failed,
  onNavigate,
}: ProfileProjectsProps) {
  const { title, action, empty, error, companyWide } = PROFILE_CONTENT.projects;

  return (
    <section aria-label={title}>
      <div className="mb-2 flex items-center justify-between">
        <h3 className="text-sm font-semibold">{title}</h3>
        <Link
          href={PROFILE_PROJECTS_HREF}
          onClick={onNavigate}
          className="text-xs font-semibold text-asquare-primary transition-colors hover:text-asquare-accent"
        >
          {action}
        </Link>
      </div>
      {projects.length === 0 ? (
        <p className="rounded-lg bg-asquare-muted/50 px-3 py-4 text-center text-xs text-muted">
          {loading ? PROFILE_CONTENT.status.loading : failed ? error : empty}
        </p>
      ) : (
        <ul className="divide-y divide-asquare-border rounded-lg border border-asquare-border">
          {projects.map((project) => (
            <li key={project.id} className="px-3 py-2.5">
              <p className="truncate text-sm font-medium">{project.title}</p>
              <p className="mt-0.5 text-xs text-muted">
                {project.projectScope === "CompanyWide"
                  ? companyWide
                  : seededDepartmentLabel(project.department?.id)}
                {" · "}
                {formatDateOnly(project.startDate)} –{" "}
                {formatDateOnly(project.endDate ?? project.startDate)}
              </p>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
