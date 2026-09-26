import { VENDORS } from "@/features/management";
import { USERS } from "@/features/people";
import { MEETINGS, PROJECTS, TASKS } from "@/features/work";
import { PAGE_HREFS } from "@/shared/config";
import type { SearchItem } from "@/shared/types";

/** Global search index, assembled here so `shared` never imports features. */
export const SEARCH_CATALOG: SearchItem[] = [
  ...TASKS.map((task) => ({
    id: task.id,
    type: "Task" as const,
    name: task.title,
    href: PAGE_HREFS.tasks,
  })),
  ...PROJECTS.map((project) => ({
    id: project.id,
    type: "Project" as const,
    name: project.name,
    href: PAGE_HREFS.projects,
  })),
  ...USERS.map((user) => ({
    id: user.id,
    type: "Employee" as const,
    name: user.name,
    href: PAGE_HREFS.employees,
  })),
  ...MEETINGS.map((meeting) => ({
    id: meeting.id,
    type: "Meeting" as const,
    name: meeting.title,
    href: PAGE_HREFS.meetings,
  })),
  ...VENDORS.map((vendor) => ({
    id: vendor.id,
    type: "Vendor" as const,
    name: vendor.name,
    href: PAGE_HREFS.vendors,
  })),
];
