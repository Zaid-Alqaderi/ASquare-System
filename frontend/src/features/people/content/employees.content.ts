export const EMPLOYEES_CONTENT = {
  title: "People directory",
  sub: "Employees, managers and freelance collaborators",
  columns: ["Department", "Role", "Points", "Availability"],
  employeeColumn: "Employee",
  availableLabel: "Active",
  onLeaveLabel: "On leave",
  summary: {
    total: "Total people",
    active: "Active now",
    onLeave: "On leave",
  },
  toolbar: {
    searchLabel: "Search people",
    searchPlaceholder: "Search by name, email or role",
    departmentLabel: "Filter by department",
    allDepartments: "All departments",
  },
  empty: {
    title: "No people found",
    description: "Try a different name or clear the department filter.",
  },
} as const;
