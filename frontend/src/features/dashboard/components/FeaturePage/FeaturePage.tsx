"use client";

import { useEffect, useState } from "react";
import { Badge, Panel } from "@/shared/components/ui";
import { departments } from "@/shared/config";
import {
  expenses,
  meetings,
  projects,
  tasks,
  users,
  vendors,
} from "../../data";
import { CalendarPage } from "../CalendarPage";
import {
  CareersManagementPage,
  ChatPage,
  ContentManagementPage,
  ServicesManagementPage,
  SubmissionInboxPage,
} from "../ManagementPages";
import { PageIcon } from "../PageIcon";
import { WebsiteManagement } from "../WebsiteManagement";
const friendly: Record<string, string> = {
  marketing: "Marketing Department",
  it: "IT Department",
  events: "Event Planning Department",
};
const t = (status: string) =>
  status === "Delayed"
    ? "red"
    : status === "Done" ||
        status === "Completed" ||
        status === "Paid" ||
        status === "Active" ||
        status === "In Progress"
      ? "teal"
      : status === "High"
        ? "red"
        : status === "Medium"
          ? "amber"
          : "slate";
export function FeaturePage({ page }: { page: string }) {
  if (page === "content") return <ContentManagementPage />;
  if (page === "careers") return <CareersManagementPage />;
  if (page === "services") return <ServicesManagementPage />;
  if (page === "submissions") return <SubmissionInboxPage />;
  if (page === "chat") return <ChatPage />;

  if (["marketing", "it", "events"].includes(page)) {
    const d = departments.find((x) => x.id === page)!;
    return (
      <div className="space-y-6">
        <div
          className="rounded-xl border border-asquare-border bg-asquare-panel shadow-card border-t-4 p-6"
          style={{ borderTopColor: d.color }}
        >
          <p className="text-sm text-muted">{d.description}</p>
          <div className="mt-6 grid grid-cols-2 gap-4 sm:grid-cols-4">
            <Stat label="Team members" value={page === "events" ? "12" : "9"} />
            <Stat
              label="Active tasks"
              value={page === "marketing" ? "17" : "14"}
            />
            <Stat label="Projects" value={page === "it" ? "8" : "7"} />
            <Stat label="Meetings this week" value="3" />
          </div>
        </div>
        <div className="grid gap-6 xl:grid-cols-2">
          <TaskTable rows={tasks.filter((x) => x.department === page)} />
          <Panel
            title={<PageTitle page="employees">Department team</PageTitle>}
            sub="People currently assigned to this department"
          >
            <div className="divide-y divide-asquare-border px-5">
              {users
                .filter((x) => x.department === page)
                .map((u) => (
                  <div
                    className="flex items-center justify-between py-3"
                    key={u.id}
                  >
                    <div>
                      <p className="font-medium">{u.name}</p>
                      <p className="text-xs text-subtle">{u.title}</p>
                    </div>
                    <span className="text-xs font-medium text-asquare-primary">
                      {u.points} pts
                    </span>
                  </div>
                ))}
            </div>
          </Panel>
        </div>
      </div>
    );
  }
  if (page === "tasks") return <TaskTable rows={tasks} full />;
  if (page === "projects")
    return (
      <Panel
        title={<PageTitle page="projects">All projects</PageTitle>}
        sub="Track delivery, ownership and project health"
      >
        <div className="grid gap-4 p-5 md:grid-cols-2">
          {projects.map((p) => (
            <div className="rounded-lg border border-asquare-border p-4" key={p.id}>
              <div className="flex justify-between">
                <div>
                  <p className="font-semibold">{p.name}</p>
                  <p className="mt-1 text-xs text-subtle">
                    <PageIcon page={p.department} className="mr-2 text-sm" />
                    {p.manager}
                  </p>
                </div>
                <Badge tone={t(p.status) as never}>{p.status}</Badge>
              </div>
              <div className="mt-5">
                <div className="mb-1.5 flex justify-between text-xs text-muted">
                  <span>Progress</span>
                  <span>{p.progress}%</span>
                </div>
                <div className="h-2 rounded bg-asquare-muted">
                  <div
                    className="h-2 rounded bg-asquare-muted0"
                    style={{ width: p.progress + "%" }}
                  />
                </div>
              </div>
              <div className="mt-4 flex justify-between text-xs text-subtle">
                <span>{p.team} team members</span>
                <span>Due {p.deadline}</span>
              </div>
            </div>
          ))}
        </div>
      </Panel>
    );
  if (page === "calendar") return <CalendarPage />;
  if (page === "meetings")
    return (
      <Panel
        title={<PageTitle page="meetings">Meetings</PageTitle>}
        sub="Company meetings and important dates"
      >
        <div className="p-5">
          <div className="mb-5 flex gap-2">
            <button className="rounded-lg bg-asquare-secondary px-3 py-2 text-xs font-semibold text-on-primary">
              All
            </button>
            <button className="rounded-lg border px-3 py-2 text-xs">
              Upcoming
            </button>
            <button className="rounded-lg border px-3 py-2 text-xs">
              Completed
            </button>
          </div>
          {meetings.map((m) => (
            <div
              key={m.id}
              className="mb-3 flex flex-wrap items-center gap-4 rounded-lg border border-asquare-border p-4"
            >
              <div className="w-20 text-sm font-semibold text-asquare-primary">
                {m.date}
              </div>
              <div className="min-w-[220px] flex-1">
                <p className="font-medium">{m.title}</p>
                <p className="mt-1 text-xs text-subtle">
                  {m.type} · {m.time} · {m.attendees} participants
                </p>
              </div>
              <span className="text-xs text-muted">
                <PageIcon page={m.department} className="mr-2 text-sm" />
                {friendly[m.department]}
              </span>
              <Badge tone={t(m.status) as never}>{m.status}</Badge>
            </div>
          ))}
        </div>
      </Panel>
    );
  if (page === "website-management") return <WebsiteManagement />;
  if (page === "employees" || page === "monitoring")
    return (
      <Panel
        title={
          <PageTitle page={page}>
            {page === "monitoring"
              ? "Team performance monitor"
              : "People directory"}
          </PageTitle>
        }
        sub={
          page === "monitoring"
            ? "Visible to Management and Administrators"
            : "Employees, managers and freelance collaborators"
        }
      >
        <div className="overflow-x-auto">
          <table className="w-full min-w-[720px]">
            <thead className="border-b border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
              <tr>
                <th className="px-5 py-3">Employee</th>
                <th>Department</th>
                <th>Role</th>
                <th>Points</th>
                <th>
                  {page === "monitoring" ? "Performance" : "Availability"}
                </th>
              </tr>
            </thead>
            <tbody>
              {users.map((u) => (
                <tr className="border-b border-asquare-border" key={u.id}>
                  <td className="px-5 py-4">
                    <p className="font-medium">{u.name}</p>
                    <p className="text-xs text-subtle">{u.email}</p>
                  </td>
                  <td>
                    <PageIcon page={u.department} className="mr-2 text-sm" />
                    {friendly[u.department].replace(" Department", "")}
                  </td>
                  <td className="text-muted">{u.title}</td>
                  <td className="font-semibold text-asquare-primary">{u.points}</td>
                  <td>
                    {u.leave ? (
                      <Badge tone="amber">On leave</Badge>
                    ) : (
                      <Badge tone="teal">Active</Badge>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Panel>
    );
  if (page === "vendors")
    return (
      <Panel
        title={<PageTitle page="vendors">Vendors directory</PageTitle>}
        sub="Event Planning partners and service providers"
      >
        <div className="grid gap-4 p-5 md:grid-cols-2 xl:grid-cols-3">
          {vendors.map((v) => (
            <div className="rounded-lg border border-asquare-border p-4" key={v.id}>
              <div className="flex justify-between">
                <p className="font-semibold">{v.name}</p>
                <Badge tone="teal">{v.status}</Badge>
              </div>
              <p className="mt-2 text-xs text-asquare-primary">{v.category}</p>
              <div className="mt-4 space-y-1 text-xs text-muted">
                <p>{v.contact}</p>
                <p>{v.phone}</p>
                <p>{v.location}</p>
              </div>
            </div>
          ))}
        </div>
      </Panel>
    );
  if (page === "budget")
    return (
      <div className="space-y-6">
        <div className="grid gap-4 sm:grid-cols-3">
          <Stat label="Total budget" value="$176,000" />
          <Stat label="Used budget" value="$107,600" />
          <Stat label="Remaining" value="$68,400" />
        </div>
        <Panel
          title={<PageTitle page="budget">Expenses</PageTitle>}
          sub="Planned and actual company spending"
        >
          <div className="divide-y divide-asquare-border">
            {expenses.map((x) => (
              <div
                className="flex items-center justify-between px-5 py-4"
                key={x.id}
              >
                <div>
                  <p className="font-medium">{x.title}</p>
                  <p className="mt-1 text-xs text-subtle">
                    <PageIcon page={x.department} className="mr-2 text-sm" />
                    {x.category} · {x.date}
                  </p>
                </div>
                <div className="flex items-center gap-5">
                  <b>${x.amount.toLocaleString()}</b>
                  <Badge tone={t(x.status) as never}>{x.status}</Badge>
                </div>
              </div>
            ))}
          </div>
        </Panel>
      </div>
    );
  return (
    <Panel
      title={
        <PageTitle page={page}>
          {page === "files"
            ? "Files Repository"
            : page === "content"
              ? "Website Content"
              : page === "careers"
                ? "Careers & applications"
                : "Services"}
        </PageTitle>
      }
      sub="This area is ready for mock workflows, filters and future API integration"
    >
      <div className="p-8 text-center">
        <div className="mx-auto grid h-12 w-12 place-items-center rounded-xl bg-asquare-muted">
          <PageIcon page={page} className="text-2xl" />
        </div>
        <h3 className="mt-4 font-semibold">
          {page === "files"
            ? "Organize company knowledge"
            : "Manage this workspace area"}
        </h3>
        <p className="mx-auto mt-2 max-w-md text-sm leading-6 text-muted">
          Use the create action to add a record. The module follows the same
          service-ready architecture used throughout A Square.
        </p>
      </div>
    </Panel>
  );
}
function Stat({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl border border-asquare-border bg-asquare-panel shadow-card p-4">
      <p className="text-xs text-muted">{label}</p>
      <p className="mt-2 text-2xl font-semibold">{value}</p>
    </div>
  );
}
function TaskTable({
  rows,
  full = false,
}: {
  rows: typeof tasks;
  full?: boolean;
}) {
  return (
    <Panel
      title={<PageTitle page="tasks">{full ? "Task management" : "Department tasks"}</PageTitle>}
      sub={full ? "Filter and follow work across every department" : undefined}
      action={
        <button className="text-xs font-semibold text-asquare-primary">Filter</button>
      }
    >
      <div className="overflow-x-auto">
        <table className="w-full min-w-[720px]">
          <thead className="border-b border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
            <tr>
              <th className="px-5 py-3">Task</th>
              <th>Department</th>
              <th>Owner</th>
              <th>Priority</th>
              <th>Deadline</th>
              <th>Status</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((x) => (
              <tr className="border-b border-asquare-border last:border-0" key={x.id}>
                <td className="px-5 py-4">
                  <p className="font-medium">{x.title}</p>
                  <p className="text-xs text-subtle">
                    {x.id} · {x.project}
                  </p>
                </td>
                <td className="text-xs">
                  <PageIcon page={x.department} className="mr-2 text-sm" />
                  {friendly[x.department].replace(" Department", "")}
                </td>
                <td>{x.assignee}</td>
                <td>
                  <Badge tone={t(x.priority) as never}>{x.priority}</Badge>
                </td>
                <td className="text-xs text-muted">{x.deadline}</td>
                <td>
                  <Badge tone={t(x.status) as never}>{x.status}</Badge>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </Panel>
  );
}
function PageTitle({ page, children }: { page: string; children: React.ReactNode }) {
  return (
    <span className="flex items-center gap-2">
      <PageIcon page={page} className="text-lg" />
      {children}
    </span>
  );
}
