export * from "./platform.types";
export * from "./theme.types";
export * from "./topbar.types";

export type Role =
  | "ADMIN"
  | "MANAGEMENT"
  | "DEPARTMENT_MANAGER"
  | "EMPLOYEE"
  | "FREELANCER";
export type DepartmentId = "marketing" | "it" | "events";
export type TaskStatus =
  | "Added"
  | "Viewed"
  | "Approved"
  | "In Progress"
  | "Done"
  | "Delayed";
export type ProjectStatus =
  | "Planning"
  | "Active"
  | "On Hold"
  | "Completed"
  | "Delayed";
export type MeetingStatus = "Upcoming" | "Completed" | "Cancelled";
export interface Department {
  id: DepartmentId;
  name: string;
  description: string;
  color: string;
}
export interface User {
  id: string;
  name: string;
  initials: string;
  email: string;
  role: Role;
  department: DepartmentId;
  title: string;
  points: number;
  leave?: string;
}
export interface Task {
  id: string;
  title: string;
  department: DepartmentId;
  assignee: string;
  project: string;
  priority: "High" | "Medium" | "Low";
  deadline: string;
  status: TaskStatus;
  viewed: boolean;
}
export interface Project {
  id: string;
  name: string;
  department: DepartmentId;
  manager: string;
  deadline: string;
  progress: number;
  status: ProjectStatus;
  team: number;
}
export interface Meeting {
  id: string;
  title: string;
  department: DepartmentId;
  date: string;
  time: string;
  type: string;
  attendees: number;
  status: MeetingStatus;
  project?: string;
}
export interface Vendor {
  id: string;
  name: string;
  category: string;
  contact: string;
  phone: string;
  location: string;
  status: "Active" | "Inactive";
}
export interface Expense {
  id: string;
  title: string;
  department: DepartmentId;
  category: string;
  amount: number;
  date: string;
  status: "Planned" | "Paid";
}
