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
  ...MEETINGS.map((meeting) => ({
    id: meeting.id,
    type: "Meeting" as const,
    name: meeting.title,
    href: PAGE_HREFS.meetings,
  })),
];
