"use client";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState } from "react";
import { BsFillMoonFill } from "react-icons/bs";
import { ImSun } from "react-icons/im";
import { Avatar, Badge, Panel } from "@/shared/components/ui";
import { departments, PAGE_HREFS, roleLabel } from "@/shared/config";
import {
  expenses,
  meetings,
  projects,
  tasks,
  users,
  vendors,
} from "../../data";
import { FeaturePage } from "../FeaturePage";
import { PageIcon } from "../PageIcon";
const nav = [
  ["OVERVIEW", ["dashboard", "calendar"]],
  ["WORK", ["tasks", "projects", "meetings"]],
  ["PEOPLE", ["employees"]],
  ["DEPARTMENTS", ["marketing", "it", "events"]],
  ["MANAGEMENT", ["careers", "services", "vendors", "budget", "monitoring"]],
  ["FILES", ["files"]],
  ["WEBSITE", ["content", "website-management"]],
] as const;
type WorkspaceItem = (typeof nav)[number][1][number];
const workspacePageHrefs: Partial<Record<WorkspaceItem, string>> = PAGE_HREFS;
const labels: Record<string, string> = {
  dashboard: "Dashboard",
  calendar: "Calendar",
  tasks: "Tasks",
  projects: "Projects",
  meetings: "Meetings",
  employees: "Employees",
  marketing: "Marketing",
  it: "IT",
  events: "Event Planning",
  careers: "Careers",
  services: "Services",
  vendors: "Vendors",
  budget: "Budget",
  monitoring: "Team Monitoring",
  files: "Files Repository",
  content: "Website Content",
  "website-management": "Website Management",
};
function tone(status: string) {
  if (["Delayed", "Cancelled"].includes(status)) return "red";
  if (
    ["Done", "Completed", "Paid", "In Progress", "Active", "Upcoming"].includes(
      status,
    )
  )
    return "teal";
  if (status === "High") return "red";
  if (status === "Medium") return "amber";
  return "slate";
}
function Metric({
  label,
  value,
  delta,
}: {
  label: string;
  value: string;
  delta: string;
}) {
  return (
    <div className="rounded-xl border border-asquare-border bg-asquare-panel shadow-card p-5">
      <p className="text-xs font-medium text-muted">{label}</p>
      <div className="mt-3 flex items-end justify-between">
        <b className="text-2xl tracking-tight">{value}</b>
        <span className="text-xs text-asquare-primary">{delta}</span>
      </div>
    </div>
  );
}
export function Workspace({ page }: { page: string }) {
  
  const router = useRouter();
  const [search, setSearch] = useState("");
  const [open, setOpen] = useState(false);
  const sidebarNavRef = useRef<HTMLElement | null>(null);
  const [theme, setTheme] = useState<"light" | "dark">(() => {
    if (typeof window === "undefined") return "light";
    return window.localStorage.getItem("a-square-theme") === "dark"
      ? "dark"
      : "light";
  });
  useEffect(() => {
    document.body.dataset.theme = theme;
    window.localStorage.setItem("a-square-theme", theme);
  }, [theme]);
  useEffect(() => {
    if (!open) return;

    const closeOnEscape = (event: KeyboardEvent) => {
      if (event.key === "Escape") setOpen(false);
    };

    document.addEventListener("keydown", closeOnEscape);
    return () => document.removeEventListener("keydown", closeOnEscape);
  }, [open]);
  useEffect(() => {
    const savedScrollTop = window.sessionStorage.getItem("a-square-sidebar-scroll");
    if (savedScrollTop && sidebarNavRef.current) {
      requestAnimationFrame(() => {
        if (sidebarNavRef.current) {
          sidebarNavRef.current.scrollTop = Number(savedScrollTop);
        }
      });
    }
  }, [page]);
  const title = labels[page] || "Dashboard";
  const all = [
    ...tasks.map((x) => ({ type: "Task", name: x.title })),
    ...projects.map((x) => ({ type: "Project", name: x.name })),
    ...users.map((x) => ({ type: "Employee", name: x.name })),
    ...meetings.map((x) => ({ type: "Meeting", name: x.title })),
    ...vendors.map((x) => ({ type: "Vendor", name: x.name })),
  ];
  const results = useMemo(
    () =>
      search.length > 1
        ? all
            .filter((x) => x.name.toLowerCase().includes(search.toLowerCase()))
            .slice(0, 6)
        : [],
    [search],
  );
  return (
    <div
      className={
        theme === "dark"
          ? "min-h-screen bg-asquare-bg text-primary"
          : "min-h-screen bg-asquare-bg text-primary"
      }
    >
      {open && (
        <button
          type="button"
          aria-label="Close navigation"
          onClick={() => setOpen(false)}
          className="fixed inset-0 z-30 bg-slate-900/40 md:hidden"
        />
      )}
      <aside
        className={
          "fixed inset-y-0 left-0 z-40 flex w-[min(16rem,calc(100vw-1rem))] flex-col border-r border-asquare-border bg-asquare-panel p-4 shadow-xl transition-transform duration-200 md:z-30 md:w-64 md:translate-x-0 md:shadow-none " +
          (open ? "translate-x-0" : "-translate-x-full md:translate-x-0")
        }
      >
        <div className="mb-8 flex items-center gap-3 px-2">
          <img
            src="/images/asquare-logos/svg/logo.svg"
            alt="A Square logo"
            className="h-9 w-9 rounded-lg object-cover"
          />
          <div>
            <b className="text-sm tracking-wide">A SQUARE</b>
            <p className="text-[10px] tracking-widest text-subtle">
              INTERNAL SYSTEM
            </p>
          </div>
        </div>
        <nav
          ref={sidebarNavRef}
          className="min-h-0 flex-1 space-y-5 overflow-y-auto pb-24"
        >
          {nav.map(([section, items]) => (
            <div key={section}>
              <p className="mb-1 px-3 text-[11px] font-semibold tracking-wider text-primary">
                {section}
              </p>
              {items.map((item) => {
                const href = workspacePageHrefs[item];
                const content = (
                  <>
                    <span className="flex h-5 w-5 shrink-0 items-center justify-center text-lg text-asquare-primary">
                      <PageIcon page={item} />
                    </span>
                    {labels[item]}
                    {(item === "monitoring" ||
                      item === "website-management") && (
                      <span className="ml-auto rounded bg-amber-50 px-1.5 py-0.5 text-[9px] text-amber-700">
                        ADMIN
                      </span>
                    )}
                  </>
                );
                const className =
                  "flex items-center gap-3 rounded-lg px-3 py-2 text-[13px] font-medium " +
                  (page === item
                    ? "bg-asquare-muted text-primary"
                    : "text-muted");

                if (!href) {
                  return (
                    <span key={item} aria-disabled="true" className={className}>
                      {content}
                    </span>
                  );
                }

                return (
                  <Link
                    key={item}
                    href={href}
                    onClick={(event) => {
                      event.preventDefault();
                      window.sessionStorage.setItem(
                        "a-square-sidebar-scroll",
                        String(sidebarNavRef.current?.scrollTop ?? 0),
                      );
                      setOpen(false);
                      router.push(href);
                    }}
                    className={`${className} transition hover:bg-asquare-muted hover:text-primary`}
                  >
                    {content}
                  </Link>
                );
              })}
            </div>
          ))}
        </nav>
        <div className="absolute bottom-5 left-4 right-4 border-t bg-asquare-panel pt-4">
          <div className="flex items-center gap-2">
            <Avatar name="Salsaabiel Derbas" initials="SD" />
            <div className="min-w-0">
              <p className="truncate text-xs font-semibold">
                Salsaabiel Derbas
              </p>
              <p className="truncate text-[10px] text-subtle">
                {roleLabel.ADMIN} · Marketing
              </p>
            </div>
          </div>
        </div>
      </aside>
      <main className="md:ml-64">
        <header className="sticky top-0 z-20 flex min-h-16 flex-wrap items-center gap-3 border-b border-asquare-border bg-asquare-surface-elevated/95 px-4 py-3 backdrop-blur md:h-16 md:flex-nowrap md:gap-4 md:px-8 md:py-0">
          <button type="button" onClick={() => setOpen(!open)} aria-label={open ? "Close navigation" : "Open navigation"} className="inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-lg border border-asquare-border bg-asquare-muted text-lg text-primary md:hidden">
            ☰
          </button>
          <div className="relative order-3 basis-full md:order-none md:max-w-md md:flex-1">
            <input
              aria-label="Global search"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="w-full rounded-lg border border-transparent bg-asquare-muted py-2 pl-9 pr-3 text-sm outline-none transition-all duration-200 hover:-translate-y-px hover:border-asquare-border-strong hover:bg-asquare-panel hover:shadow-md focus:border-asquare-border-strong focus:ring-2 focus:ring-asquare-ring/40"
              placeholder="Search everything…"
            />
            <span className="absolute left-3 top-2 text-subtle">⌕</span>
            {results.length > 0 && (
              <div className="absolute top-11 w-full overflow-hidden rounded-lg border border-asquare-border bg-asquare-panel shadow-lg">
                {results.map((x) => (
                  <div
                    key={x.type + x.name}
                    className="flex justify-between px-3 py-2.5 hover:bg-asquare-muted"
                  >
                    <span>{x.name}</span>
                    <span className="text-xs text-subtle">{x.type}</span>
                  </div>
                ))}
              </div>
            )}
          </div>
          <div className="ml-auto flex shrink-0 items-center gap-2 sm:gap-3">
            <button
              type="button"
              onClick={() => setTheme(theme === "light" ? "dark" : "light")}
              className="flex h-9 w-9 items-center justify-center rounded-full bg-asquare-muted text-lg text-asquare-primary transition hover:bg-asquare-input"
              aria-label={
                theme === "light"
                  ? "Switch to dark mode"
                  : "Switch to light mode"
              }
              title={theme === "light" ? "Dark mode" : "Light mode"}
            >
              {theme === "light" ? (
                <BsFillMoonFill aria-hidden="true" />
              ) : (
                <ImSun aria-hidden="true" />
              )}
            </button>
            <Avatar name="Salsaabiel Derbas" initials="SD" />
          </div>
        </header>
        <div className="mx-auto min-w-0 max-w-[1550px] p-4 md:p-8">
          <div className="mb-7 flex flex-wrap items-end justify-between gap-3">
            <div>
              <div className="mb-2 text-xs font-medium text-subtle">
                A SQUARE / {title.toUpperCase()}
              </div>
              <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
            </div>
            <button className="rounded-lg bg-asquare-secondary px-4 py-2.5 text-sm font-semibold text-on-primary hover:bg-asquare-primary-600">
              +{" "}
              {page === "tasks"
                ? "New task"
                : page === "meetings"
                  ? "New meeting"
                  : "Create new"}
            </button>
          </div>
          {page === "dashboard" ? <Dashboard /> : <FeaturePage page={page} />}
        </div>
      </main>
    </div>
  );
}
function Dashboard() {
  return (
    <div className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <Metric label="Active projects" value="24" delta="+3 this month" />
        <Metric label="Pending tasks" value="42" delta="8 due today" />
        <Metric label="Completed tasks" value="186" delta="+12% vs Aug" />
        <Metric
          label="Budget remaining"
          value="$68,400"
          delta="61% available"
        />
      </div>
      <div className="grid gap-6 xl:grid-cols-[1.45fr_1fr]">
        <Panel
          title={
            <span className="flex items-center gap-2">
              <PageIcon page="tasks" className="text-lg" />
              Tasks needing attention
            </span>
          }
          action={
            <button className="text-xs font-semibold text-asquare-primary">
              View all →
            </button>
          }
        >
          <div className="overflow-x-auto">
            <table className="w-full min-w-[620px]">
              <thead className="border-b border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
                <tr>
                  <th className="px-5 py-3">Task</th>
                  <th>Owner</th>
                  <th>Due</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {tasks.slice(0, 4).map((t) => (
                  <tr
                    key={t.id}
                    className="border-b border-asquare-border last:border-0"
                  >
                    <td className="px-5 py-3">
                      <p className="font-medium">{t.title}</p>
                      <p className="mt-1 text-xs text-subtle">
                        <PageIcon page={t.department} className="mr-2 text-sm" />
                        {t.project}
                      </p>
                    </td>
                    <td className="text-primary">{t.assignee}</td>
                    <td className="text-xs text-muted">{t.deadline}</td>
                    <td>
                      <Badge tone={tone(t.status) as never}>{t.status}</Badge>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Panel>
        <Panel
          title={
            <span className="flex items-center gap-2">
              <PageIcon page="meetings" className="text-lg" />
              Upcoming meetings
            </span>
          }
          action={
            <button className="flex items-center gap-1 text-xs font-semibold text-asquare-primary">
              <PageIcon page="calendar" />
              Calendar →
            </button>
          }
        >
          <div className="divide-y divide-asquare-border px-5">
            {meetings.slice(0, 3).map((m) => (
              <div key={m.id} className="flex gap-3 py-4">
                <div className="w-10 rounded-lg bg-asquare-muted pt-1 text-center text-xs font-semibold text-asquare-primary">
                  <div className="text-[10px]">SEP</div>
                  <div className="text-base">
                    {m.date === "Today" ? "01" : "03"}
                  </div>
                </div>
                <div>
                  <p className="font-medium">{m.title}</p>
                  <p className="mt-1 text-xs text-subtle">
                    {m.time} · {m.type}
                  </p>
                </div>
              </div>
            ))}
          </div>
        </Panel>
      </div>
      <section>
        <div className="mb-3 flex items-center justify-between">
          <h2 className="font-semibold">Department overview</h2>
          <button className="text-xs font-semibold text-asquare-primary">
            All departments →
          </button>
        </div>
        <div className="grid gap-4 lg:grid-cols-3">
          {departments.map((d, i) => (
            <div className="rounded-xl border border-asquare-border bg-asquare-panel shadow-card p-5" key={d.id}>
              <div className="flex items-center justify-between">
                <div className="flex items-center gap-2">
                    <PageIcon page={d.id} className="text-lg" />
                  <b>{d.name}</b>
                </div>
                <span className="text-xs text-subtle">View →</span>
              </div>
              <p className="mt-3 min-h-10 text-xs leading-5 text-muted">
                {d.description}
              </p>
              <div className="mt-5 grid grid-cols-3 border-t pt-4 text-center">
                <div>
                  <b>{[17, 14, 11][i]}</b>
                  <p className="mt-1 text-[10px] text-subtle">Tasks</p>
                </div>
                <div>
                  <b>{[7, 8, 9][i]}</b>
                  <p className="mt-1 text-[10px] text-subtle">Projects</p>
                </div>
                <div>
                  <b>{[3, 2, 4][i]}</b>
                  <p className="mt-1 text-[10px] text-subtle">Meetings</p>
                </div>
              </div>
            </div>
          ))}
        </div>
      </section>
    </div>
  );
}
