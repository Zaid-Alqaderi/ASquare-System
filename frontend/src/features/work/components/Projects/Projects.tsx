"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect, useMemo, useState } from "react";
import { FiChevronDown, FiFolder, FiSearch } from "react-icons/fi";
import { api, describeApiError } from "@/shared/lib/api";
import type { ProjectStatus, ProjectSummary } from "@/shared/lib/api";
import { PROJECT_STATUSES } from "@/shared/lib/api/types/projects.types";
import { Notice } from "@/shared/components/data-panels/Notice";
import { SEEDED_DEPARTMENTS } from "@/shared/components/data-panels/departments";
import { PROJECT_STATUS_LABEL } from "@/features/projects";
import {
  hasPermission,
  hasRole,
  useEffectivePermissions,
} from "@/shared/hooks/useEffectivePermissions";
import { ProjectCard, ProjectCardSkeleton } from "./ProjectCard";
import { ProjectRoadmap } from "./ProjectRoadmap";
import { CreateProjectModal } from "./CreateProjectModal";
import {
  SORTS,
  compareProjects,
  projectState,
  type ProjectSort,
  type ProjectState,
} from "./projects.utils";

// D-041: real internal.projects rows via the Projects module's (provisional) API, not calendar_entries.
// The whole set is loaded (a company has tens of projects, not thousands) so the phase counts, search and
// roadmap are exact and filtering is instant. Only status, department and archived state are filtered server-side.
const PAGE_SIZE = 100;
const MAX_PAGES = 10;

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

type PhaseFilter = "All" | "Active" | "Completed" | "Archived";
type ScopeFilter = "All" | "CompanyWide" | "Department";

const PHASE_TABS: { value: PhaseFilter; label: string }[] = [
  { value: "All", label: "All projects" },
  { value: "Active", label: "Active" },
  { value: "Completed", label: "Completed" },
  { value: "Archived", label: "Archived" },
];

const controlClass =
  "min-h-10 cursor-pointer rounded-lg border border-asquare-input bg-asquare-panel px-3 text-xs text-primary outline-none transition-colors duration-200 focus:border-asquare-primary focus-visible:ring-2 focus-visible:ring-asquare-primary/40";

export default function Projects() {
  const router = useRouter();
  const permissions = useEffectivePermissions();
  const canCreate =
    hasRole(permissions, "CEO") ||
    hasRole(permissions, "Administration") ||
    hasPermission(permissions, "Projects.ManageAll");
  // Fixed for the life of the page so every card agrees on what "today" is.
  const today = useMemo(() => new Date(), []);

  const [status, setStatus] = useState<ProjectStatus | "">("");
  const [departmentId, setDepartmentId] = useState("");
  const [includeArchived, setIncludeArchived] = useState(true);
  const [projects, setProjects] = useState<ProjectSummary[]>([]);
  const [truncated, setTruncated] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  const [search, setSearch] = useState("");
  const [phase, setPhase] = useState<PhaseFilter>("All");
  const [scope, setScope] = useState<ScopeFilter>("All");
  const [sort, setSort] = useState<ProjectSort>("start");
  const [showRoadmap, setShowRoadmap] = useState(true);
  const [creating, setCreating] = useState(false);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    (async () => {
      try {
        const collected: ProjectSummary[] = [];
        let more = false;
        for (let page = 1; page <= MAX_PAGES; page += 1) {
          const result = await api.projects.list(
            {
              status: status || null,
              departmentId: departmentId || null,
              includeArchived,
              page,
              pageSize: PAGE_SIZE,
            },
            controller.signal,
          );
          collected.push(...result.items);
          more = collected.length < result.totalCount;
          if (!more || result.items.length === 0) break;
        }
        setProjects(collected);
        setTruncated(more);
        setError(null);
      } catch (caught) {
        if (!isAbort(caught))
          setError(describeApiError(caught, "Projects could not be loaded."));
      } finally {
        if (!controller.signal.aborted) setLoading(false);
      }
    })();
    return () => controller.abort();
  }, [status, departmentId, includeArchived, reloadKey]);

  const query = search.trim().toLowerCase();
  const scoped = useMemo(
    () =>
      projects.filter((project) => {
        if (scope === "CompanyWide" && project.departmentId) return false;
        if (scope === "Department" && !project.departmentId) return false;
        if (!query) return true;
        return `${project.name} ${project.owner.name}`
          .toLowerCase()
          .includes(query);
      }),
    [projects, scope, query],
  );

  const counts = useMemo(() => {
    const result: Record<PhaseFilter, number> = {
      All: scoped.length,
      Active: 0,
      Completed: 0,
      Archived: 0,
    };
    for (const project of scoped) {
      const state: ProjectState = projectState(project);
      if (state === "Active" || state === "Completed" || state === "Archived")
        result[state] += 1;
    }
    return result;
  }, [scoped]);

  const visible = useMemo(
    () =>
      scoped
        .filter(
          (project) => phase === "All" || projectState(project) === phase,
        )
        .sort(compareProjects(sort)),
    [scoped, phase, sort],
  );

  const hasFilters = Boolean(
    query || phase !== "All" || scope !== "All" || departmentId || status,
  );

  const clearFilters = () => {
    setSearch("");
    setPhase("All");
    setScope("All");
    setDepartmentId("");
    setStatus("");
  };

  const openProject = (project: ProjectSummary) =>
    router.push(`/projects/${project.id}`);

  return (
    <div className="space-y-6">
      <section className="overflow-hidden rounded-2xl border border-asquare-border bg-gradient-to-br from-asquare-primary-700 via-asquare-primary-600 to-asquare-primary-500 p-6 text-on-primary shadow-lg md:p-8">
        <div className="flex flex-wrap items-start justify-between gap-5">
          <div>
            <div className="mb-3 flex items-center gap-2 text-sm font-medium text-on-primary/85">
              <FiFolder aria-hidden /> Project portfolio
            </div>
            <h1 className="text-2xl font-semibold tracking-tight md:text-3xl">
              Projects
            </h1>
            <p className="mt-2 max-w-xl text-sm leading-6 text-on-primary/85">
              Every department and company-wide project, where it stands and
              when it lands.
            </p>
          </div>
          <button
            type="button"
            disabled={!canCreate}
            onClick={() => setCreating(true)}
            className="inline-flex min-h-10 cursor-pointer items-center gap-2 rounded-xl bg-white/20 px-4 text-sm font-semibold text-on-primary shadow-sm transition-colors hover:bg-white/30 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white disabled:cursor-not-allowed disabled:opacity-50"
          >
            New project
          </button>
        </div>

        <div
          role="group"
          aria-label="Filter by state"
          className="mt-7 grid grid-cols-2 gap-3 lg:grid-cols-4"
        >
          {PHASE_TABS.map((tab) => {
            const active = phase === tab.value;
            return (
              <button
                key={tab.value}
                type="button"
                aria-pressed={active}
                onClick={() => setPhase(tab.value)}
                className={`cursor-pointer rounded-xl border px-4 py-3 text-left transition-colors duration-200 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white ${
                  active
                    ? "border-white bg-white text-asquare-primary-700"
                    : "border-white/25 bg-white/10 hover:bg-white/20"
                }`}
              >
                <span
                  className={`block text-[11px] font-semibold uppercase tracking-wide ${active ? "text-asquare-primary-700/80" : "text-on-primary/80"}`}
                >
                  {tab.label}
                </span>
                <span className="mt-1 block text-2xl font-semibold tabular-nums">
                  {loading && projects.length === 0 ? "-" : counts[tab.value]}
                </span>
              </button>
            );
          })}
        </div>
      </section>

      <div className="flex flex-wrap items-center gap-2">
        <label className="relative min-w-[14rem] flex-1 sm:max-w-sm">
          <span className="sr-only">Search projects</span>
          <FiSearch
            aria-hidden
            className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-subtle"
          />
          <input
            type="search"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            placeholder="Search by name or owner"
            className={`${controlClass} w-full cursor-text pl-9`}
          />
        </label>
        <select
          aria-label="Scope"
          value={scope}
          onChange={(event) => {
            const next = event.target.value as ScopeFilter;
            setScope(next);
            if (next === "CompanyWide") setDepartmentId("");
          }}
          className={controlClass}
        >
          <option value="All">All scopes</option>
          <option value="CompanyWide">Company-wide</option>
          <option value="Department">Department</option>
        </select>
        <select
          aria-label="Department"
          value={departmentId}
          disabled={scope === "CompanyWide"}
          onChange={(event) => setDepartmentId(event.target.value)}
          className={`${controlClass} disabled:cursor-not-allowed disabled:opacity-50`}
        >
          <option value="">Any department</option>
          {SEEDED_DEPARTMENTS.map((department) => (
            <option key={department.id} value={department.id}>
              {department.label}
            </option>
          ))}
        </select>
        <select
          aria-label="Status"
          value={status}
          onChange={(event) => setStatus(event.target.value as ProjectStatus | "")}
          className={controlClass}
        >
          <option value="">Any status</option>
          {PROJECT_STATUSES.map((value) => (
            <option key={value} value={value}>
              {PROJECT_STATUS_LABEL[value]}
            </option>
          ))}
        </select>
        <label className="flex min-h-10 cursor-pointer items-center gap-2 text-xs text-primary">
          <input
            type="checkbox"
            checked={includeArchived}
            onChange={(event) => setIncludeArchived(event.target.checked)}
            className="size-3.5 cursor-pointer"
          />
          Include archived
        </label>
        <select
          aria-label="Sort by"
          value={sort}
          onChange={(event) => setSort(event.target.value as ProjectSort)}
          className={controlClass}
        >
          {SORTS.map((option) => (
            <option key={option.value} value={option.value}>
              Sort: {option.label}
            </option>
          ))}
        </select>
        {hasFilters && (
          <button
            type="button"
            onClick={clearFilters}
            className="min-h-10 cursor-pointer px-1 text-xs font-semibold text-asquare-accent hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary"
          >
            Clear filters
          </button>
        )}
      </div>

      {error && (
        <Notice
          tone="error"
          action={
            <button
              type="button"
              onClick={reload}
              className="cursor-pointer font-semibold underline"
            >
              Retry
            </button>
          }
        >
          {error}
        </Notice>
      )}
      {truncated && (
        <Notice tone="warning">
          There are more than {PAGE_SIZE * MAX_PAGES} projects, so only the
          first {PAGE_SIZE * MAX_PAGES} are shown. Narrow the department or
          status to see the rest.
        </Notice>
      )}

      {visible.length > 0 && (
        <section className="overflow-hidden rounded-2xl border border-asquare-border bg-asquare-panel shadow-card">
          <button
            type="button"
            aria-expanded={showRoadmap}
            aria-controls="projects-roadmap"
            onClick={() => setShowRoadmap((open) => !open)}
            className="flex w-full cursor-pointer items-center justify-between gap-3 px-5 py-4 text-left focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-asquare-primary"
          >
            <span>
              <span className="block font-semibold text-primary">Roadmap</span>
              <span className="mt-0.5 block text-xs text-muted">
                {visible.length} project{visible.length === 1 ? "" : "s"} on one
                timeline
              </span>
            </span>
            <FiChevronDown
              aria-hidden
              className={`shrink-0 text-muted transition-transform duration-200 motion-reduce:transition-none ${showRoadmap ? "rotate-180" : ""}`}
            />
          </button>
          {showRoadmap && (
            <div
              id="projects-roadmap"
              className="border-t border-asquare-border"
            >
              <ProjectRoadmap
                projects={visible}
                today={today}
                onOpen={openProject}
              />
            </div>
          )}
        </section>
      )}

      {loading && projects.length === 0 && (
        <div
          className="grid gap-4 md:grid-cols-2 xl:grid-cols-3"
          aria-busy="true"
          aria-label="Loading projects"
        >
          {Array.from({ length: 6 }, (_, index) => (
            <ProjectCardSkeleton key={index} />
          ))}
        </div>
      )}

      {!loading && !error && visible.length === 0 && (
        <div className="rounded-2xl border border-dashed border-asquare-border px-6 py-16 text-center">
          <span className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-asquare-muted text-xl text-asquare-primary">
            <FiFolder aria-hidden />
          </span>
          <p className="mt-4 font-semibold text-primary">
            {hasFilters ? "No projects match these filters" : "No projects yet"}
          </p>
          <p className="mt-1 text-xs text-muted">
            {hasFilters
              ? "Try loosening a filter or clearing the search."
              : "Create the first project to start planning the work."}
          </p>
          {hasFilters && (
            <button
              type="button"
              onClick={clearFilters}
              className="mt-5 min-h-10 cursor-pointer rounded-lg border border-asquare-input px-4 text-xs font-semibold text-primary transition-colors duration-200 hover:bg-asquare-primary/10 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary"
            >
              Clear filters
            </button>
          )}
        </div>
      )}

      {visible.length > 0 && (
        <div
          className={`grid gap-4 transition-opacity duration-200 md:grid-cols-2 xl:grid-cols-3 ${loading ? "opacity-60" : ""}`}
        >
          {visible.map((project) => (
            <ProjectCard
              key={project.id}
              project={project}
              today={today}
              onOpen={() => openProject(project)}
            />
          ))}
        </div>
      )}
      {creating && (
        <CreateProjectModal
          onClose={() => setCreating(false)}
          onCreated={(project) => router.push(`/projects/${project.id}`)}
        />
      )}
    </div>
  );
}
