export const DASHBOARD_CONTENT = {
  tasks: {
    title: "Tasks needing attention",
    action: "View all",
    href: "/work/tasks",
    columns: ["Task", "Owner", "Due", "Status"],
    empty: "No open tasks need attention.",
    unassigned: "Unassigned",
  },
  meetings: {
    title: "Upcoming meetings",
    action: "Calendar",
    href: "/overview/calendar",
    attendees: "attendees",
    allDay: "All day",
    empty: "No upcoming meetings.",
  },
  status: {
    loading: "Loading…",
    tasksError: "Tasks could not be loaded.",
    projectsError: "Projects could not be loaded.",
    calendarError: "Calendar entries could not be loaded.",
    retry: "Retry",
  },
} as const;
