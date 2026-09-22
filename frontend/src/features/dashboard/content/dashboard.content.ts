export const DASHBOARD_CONTENT = {
  tasks: {
    title: "Tasks needing attention",
    action: "View all",
    href: "/work/tasks",
    columns: ["Task", "Owner", "Due", "Status"],
  },
  meetings: {
    title: "Upcoming meetings",
    action: "Calendar",
    href: "/overview/calendar",
    month: "SEP",
    attendees: "attendees",
  },
  departments: {
    title: "Department overview",
    view: "View",
    labels: { tasks: "Tasks", projects: "Projects", meetings: "Meetings" },
  },
} as const;
