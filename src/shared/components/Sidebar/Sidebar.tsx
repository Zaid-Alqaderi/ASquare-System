"use client";
import Link from "next/link";
import { Avatar } from "@/shared/components/ui";
import { roleLabel } from "@/shared/config";

const nav = [
  ["OVERVIEW", ["dashboard", "calendar"]],
  ["WORK", ["tasks", "projects", "meetings"]],
  ["PEOPLE", ["employees"]],
  ["DEPARTMENTS", ["marketing", "it", "events"]],
  ["MANAGEMENT", ["careers", "services", "vendors", "budget", "monitoring"]],
  ["FILES", ["files"]],
  ["WEBSITE", ["content", "website-management"]],
] as const;

export const pageLabels: Record<string, string> = {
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

export function Sidebar() {
  return (
    <aside className="fixed inset-y-0 left-0 z-30 hidden w-64 flex-col overflow-hidden border-r border-asquare-border bg-asquare-panel p-4 md:flex">
      <div className="mb-8 flex items-center gap-3 px-2">
        <div className="grid h-9 w-9 place-items-center rounded-lg bg-asquare-secondary font-bold text-on-secondary">
          A
        </div>
        <div>
          <b className="text-sm tracking-wide">A SQUARE</b>
          <p className="text-[10px] tracking-widest text-muted">INTERNAL</p>
        </div>
      </div>
      <nav className="flex-1 space-y-5 overflow-y-auto pb-4">
        {nav.map(([section, items]) => (
          <div key={section}>
            <p className="mb-1 px-3 text-[10px] font-semibold tracking-wider text-muted">
              {section}
            </p>
            {items.map((item) => (
              <Link
                key={item}
                href={`/${item}`}
                className={
                  "flex items-center gap-3 rounded-lg px-3 py-2 text-[13px] font-medium transition hover:bg-asquare-muted hover:text-primary " +
                  "text-muted"
                }
              >
                <span className="w-4 text-center">{icons[item]}</span>
                {pageLabels[item]}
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
      <div className="absolute bottom-5 left-4 right-4 mt-auto shrink-0 border-t border-asquare-border bg-asquare-panel pt-4 md:static">
        <div className="flex items-center gap-2">
          <Avatar name="Salsaabiel Derbas" initials="SD" />
          <div className="min-w-0">
            <p className="truncate text-xs font-semibold">Salsaabiel Derbas</p>
            <p className="truncate text-[10px] text-muted">
              {roleLabel.ADMIN} · Marketing
            </p>
          </div>
        </div>
      </div>
    </aside>
  );
}
