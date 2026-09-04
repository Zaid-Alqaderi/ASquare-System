"use client";
import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { MdDarkMode, MdWbSunny } from "react-icons/md";
import { Avatar } from "@/shared/components/ui";
import { roleLabel } from "@/shared/config";
import {
  meetings,
  projects,
  tasks,
  users,
  vendors,
} from "@/shared/data/mock-data";
import { FeaturePage } from "./FeaturePage";
import { Dashboard } from "../calender/components/Dashboard";

const nav = [
  ["OVERVIEW", ["dashboard", "calendar"]],
  ["WORK", ["tasks", "projects", "meetings"]],
  ["PEOPLE", ["employees"]],
  ["DEPARTMENTS", ["marketing", "it", "events"]],
  ["MANAGEMENT", ["careers", "services", "vendors", "budget", "monitoring"]],
  ["FILES", ["files"]],
  ["WEBSITE", ["content", "website-management"]],
] as const;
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
const icons: Record<string, string> = {
  dashboard: "▦",
  calendar: "□",
  tasks: "✓",
  projects: "◇",
  meetings: "◌",
  employees: "♙",
  marketing: "◈",
  it: "⌘",
  events: "✦",
  careers: "▤",
  services: "◫",
  vendors: "♧",
  budget: "$",
  monitoring: "◒",
  files: "▱",
  content: "◧",
  "website-management": "◫",
};

export function Workspace({ page }: { page: string }) {
  const [search, setSearch] = useState("");
  const [open, setOpen] = useState(false);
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
          ? "min-h-screen bg-slate-950 text-slate-100"
          : "min-h-screen bg-sand text-slate-900"
      }
    >
      <aside
        className={
          "fixed inset-y-0 left-0 z-30 hidden w-64 border-r border-slate-200 bg-white p-4 md:block " +
          (open ? "" : "")
        }
      >
        <div className="mb-8 flex items-center gap-3 px-2">
          <div className="grid h-9 w-9 place-items-center rounded-lg bg-brand-700 font-bold text-white">
            A
          </div>
          <div>
            <b className="text-sm tracking-wide">A SQUARE</b>
            <p className="text-[10px] tracking-widest text-slate-400">
              INTERNAL
            </p>
          </div>
        </div>
        <nav className="space-y-5">
          {nav.map(([section, items]) => (
            <div key={section}>
              <p className="mb-1 px-3 text-[10px] font-semibold tracking-wider text-slate-400">
                {section}
              </p>
              {items.map((item) => (
                <Link
                  key={item}
                  href={"/" + item}
                  className={"nav-link " + (page === item ? "active" : "")}
                >
                  <span className="w-4 text-center">{icons[item]}</span>
                  {labels[item]}
                  {(item === "monitoring" || item === "website-management") && (
                    <span className="ml-auto rounded bg-amber-50 px-1.5 py-0.5 text-[9px] text-amber-700">
                      ADMIN
                    </span>
                  )}
                </Link>
              ))}
            </div>
          ))}
        </nav>
        <div className="absolute bottom-5 left-4 right-4 border-t pt-4">
          <div className="flex items-center gap-2">
            <Avatar name="Salsaabiel Derbas" initials="SD" />
            <div className="min-w-0">
              <p className="truncate text-xs font-semibold">
                Salsaabiel Derbas
              </p>
              <p className="truncate text-[10px] text-slate-400">
                {roleLabel.ADMIN} · Marketing
              </p>
            </div>
          </div>
        </div>
      </aside>
      <main className="md:ml-64">
        <header className="sticky top-0 z-20 flex h-16 items-center gap-4 border-b border-slate-200 bg-white/95 px-4 backdrop-blur md:px-8">
          <button onClick={() => setOpen(!open)} className="md:hidden">
            ☰
          </button>
          <div className="relative max-w-md flex-1">
            <input
              aria-label="Global search"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="w-full rounded-lg bg-slate-100 py-2 pl-9 pr-3 text-sm outline-none focus:ring-2 focus:ring-brand-100"
              placeholder="Search everything…"
            />
            <span className="absolute left-3 top-2 text-slate-400">⌕</span>
            {results.length > 0 && (
              <div className="absolute top-11 w-full overflow-hidden rounded-lg border border-slate-200 bg-white shadow-lg">
                {results.map((x) => (
                  <div
                    key={x.type + x.name}
                    className="flex justify-between px-3 py-2.5 hover:bg-slate-50"
                  >
                    <span>{x.name}</span>
                    <span className="text-xs text-slate-400">{x.type}</span>
                  </div>
                ))}
              </div>
            )}
          </div>
          <button
            type="button"
            onClick={() => setTheme(theme === "light" ? "dark" : "light")}
            className="relative flex h-9 w-9 items-center justify-center rounded-full bg-slate-100 text-slate-600 transition hover:bg-slate-200"
            aria-label="Toggle dark mode"
          >
            <span className="relative h-[1.15rem] w-[1.15rem]">
              <MdWbSunny
                className={`absolute h-[1.15rem] w-[1.15rem] text-brand-500 transition-all duration-300 ${
                  theme === "dark"
                    ? "scale-100 rotate-0 opacity-100"
                    : "scale-50 rotate-90 opacity-0"
                }`}
                aria-hidden
              />
              <MdDarkMode
                className={`absolute h-[1.15rem] w-[1.15rem] text-brand-500 transition-all duration-300 ${
                  theme === "dark"
                    ? "scale-50 -rotate-90 opacity-0"
                    : "scale-100 rotate-0 opacity-100"
                }`}
                aria-hidden
              />
            </span>
          </button>
          <button
            className="relative rounded-lg p-2 text-slate-500 hover:bg-slate-100"
            aria-label="Notifications"
          >
            ♧
            <span className="absolute right-1 top-1 h-1.5 w-1.5 rounded-full bg-red-500" />
          </button>
          <Avatar name="Salsaabiel Derbas" initials="SD" />
        </header>
        <div className="mx-auto max-w-[1550px] p-4 md:p-8">
          <div className="mb-7 flex flex-wrap items-end justify-between gap-3">
            <div>
              <div className="mb-2 text-xs font-medium text-slate-400">
                A SQUARE / {title.toUpperCase()}
              </div>
              <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
            </div>
            <button className="rounded-lg bg-brand-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-brand-600">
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
