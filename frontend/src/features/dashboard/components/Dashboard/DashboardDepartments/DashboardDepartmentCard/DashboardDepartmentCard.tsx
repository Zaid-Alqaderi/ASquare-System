import Link from "next/link";
import { FiArrowUpRight } from "react-icons/fi";
import { PAGE_HREFS } from "@/shared/config/sidebar.config";
import type { Department } from "@/shared/types";
import { DASHBOARD_CONTENT } from "@/features/dashboard/content";
import type { DepartmentOverview } from "@/features/dashboard/types";

interface DashboardDepartmentCardProps {
  department: Department;
  overview: DepartmentOverview;
}

export default function DashboardDepartmentCard({
  department,
  overview,
}: DashboardDepartmentCardProps) {
  const { view, labels } = DASHBOARD_CONTENT.departments;
  const counts = [
    { label: labels.tasks, value: overview.tasks },
    { label: labels.projects, value: overview.projects },
    { label: labels.meetings, value: overview.meetings },
  ];

  return (
    <Link
      href={PAGE_HREFS[department.id]}
      aria-label={`${view} ${department.name}`}
      className="group relative block overflow-hidden rounded-xl border border-asquare-border bg-asquare-panel p-5 shadow-card transition-colors duration-200 hover:border-asquare-border-strong"
    >
      <span
        aria-hidden
        className="absolute inset-x-0 top-0 h-1"
        style={{ background: department.color }}
      />
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-2.5">
          <span
            aria-hidden
            className="h-3 w-3 rounded-full"
            style={{ background: department.color }}
          />
          <b>{department.name}</b>
        </div>
        <FiArrowUpRight
          aria-hidden
          className="text-lg text-subtle transition-colors duration-200 group-hover:text-asquare-primary"
        />
      </div>
      <p className="mt-3 min-h-10 text-xs leading-5 text-muted">
        {department.description}
      </p>
      <dl className="mt-5 grid grid-cols-3 gap-2 border-t border-asquare-border pt-4 text-center">
        {counts.map((count) => (
          <div key={count.label} className="rounded-lg bg-asquare-muted/50 py-2">
            <dd className="text-lg font-semibold tabular-nums">{count.value}</dd>
            <dt className="mt-0.5 text-[11px] text-muted">{count.label}</dt>
          </div>
        ))}
      </dl>
    </Link>
  );
}
