import type { IconType } from "react-icons";
import { AiFillProject } from "react-icons/ai";
import { BsFillCalendarRangeFill } from "react-icons/bs";
import { FaTheaterMasks } from "react-icons/fa";
import {
  FaBriefcase,
  FaFolderOpen,
  FaHandshakeSimple,
  FaPeopleGroup,
} from "react-icons/fa6";
import { LuTrendingUpDown } from "react-icons/lu";
import {
  MdComputer,
  MdChat,
  MdInbox,
  MdGroups,
  MdMiscellaneousServices,
  MdTask,
  MdWeb,
  MdWebAsset,
} from "react-icons/md";
import { RiDashboardHorizontalFill } from "react-icons/ri";
import { SiGooglemeet } from "react-icons/si";

export const SIDEBAR_NAV = [
  ["OVERVIEW", ["dashboard", "calendar"]],
  ["WORK", ["tasks", "projects", "meetings"]],
  ["PEOPLE", ["employees", "chat"]],
  ["DEPARTMENTS", ["marketing", "it", "events"]],
  ["MANAGEMENT", ["careers", "services", "submissions", "vendors", "monitoring"]],
  ["FILES", ["files"]],
  ["WEBSITE", ["content", "website-management"]],
] as const;

export type SidebarSection = (typeof SIDEBAR_NAV)[number][0];
export type SidebarPage = (typeof SIDEBAR_NAV)[number][1][number];

export const PAGE_HREFS: Record<SidebarPage, string> = {
  dashboard: "/overview/dashboard",
  calendar: "/overview/calendar",
  tasks: "/work/tasks",
  projects: "/work/projects",
  meetings: "/work/meetings",
  employees: "/people/employees",
  chat: "/chat",
  marketing: "/departments/marketing",
  it: "/departments/it",
  events: "/departments/events",
  careers: "/management/careers",
  services: "/management/services",
  submissions: "/management/submissions",
  vendors: "/management/vendors",
  monitoring: "/management/monitoring",
  files: "/files/repository",
  content: "/website/content",
  "website-management": "/website/website-management",
};

export const SECTION_HREFS: Record<Lowercase<SidebarSection>, string> = {
  overview: "/overview/dashboard",
  work: "/work/tasks",
  people: "/people/employees",
  departments: "/departments/marketing",
  management: "/management/careers",
  files: "/files/repository",
  website: "/website/content",
};

export const pageLabels: Record<SidebarPage, string> = {
  dashboard: "Dashboard",
  calendar: "Calendar",
  tasks: "Tasks",
  projects: "Projects",
  meetings: "Meetings",
  employees: "Employees",
  chat: "Chat",
  marketing: "Marketing",
  it: "IT",
  events: "Event Planning",
  careers: "Careers",
  services: "Services",
  submissions: "Submissions",
  vendors: "Vendors",
  monitoring: "Team Monitoring",
  files: "Files Repository",
  content: "Website Content",
  "website-management": "Website Management",
};

export const PAGE_ICONS: Record<SidebarPage, IconType> = {
  dashboard: RiDashboardHorizontalFill,
  calendar: BsFillCalendarRangeFill,
  tasks: MdTask,
  projects: AiFillProject,
  marketing: LuTrendingUpDown,
  it: MdComputer,
  events: FaTheaterMasks,
  meetings: SiGooglemeet,
  employees: FaPeopleGroup,
  chat: MdChat,
  careers: FaBriefcase,
  services: MdMiscellaneousServices,
  submissions: MdInbox,
  vendors: FaHandshakeSimple,
  monitoring: MdGroups,
  files: FaFolderOpen,
  content: MdWebAsset,
  "website-management": MdWeb,
};

export const SIDEBAR_ADMIN_PAGES = [
  "monitoring",
  "website-management",
] as const;

export function isSidebarAdminPage(page: SidebarPage) {
  return (SIDEBAR_ADMIN_PAGES as readonly SidebarPage[]).includes(page);
}
