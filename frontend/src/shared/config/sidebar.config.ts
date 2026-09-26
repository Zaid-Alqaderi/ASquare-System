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
  MdApi,
  MdComputer,
  MdLanguage,
  MdMiscellaneousServices,
  MdTask,
} from "react-icons/md";
import { RiDashboardHorizontalFill } from "react-icons/ri";
import { IoChatbubbles } from "react-icons/io5";
import { SiGooglemeet } from "react-icons/si";

export const SIDEBAR_NAV = [
  ["OVERVIEW", ["dashboard", "calendar"]],
  ["WORK", ["tasks", "projects", "meetings"]],
  ["PEOPLE", ["employees"]],
  ["COMMUNICATION", ["chat"]],
  ["DEPARTMENTS", ["marketing", "it", "events"]],
  ["MANAGEMENT", ["careers", "services", "vendors"]],
  ["FILES", ["files"]],
  ["SERVICES", ["websites", "api-ecosystem"]],
] as const;

export type SidebarPage = (typeof SIDEBAR_NAV)[number][1][number];

export const PAGE_HREFS: Record<SidebarPage, string> = {
  dashboard: "/overview/dashboard",
  calendar: "/overview/calendar",
  tasks: "/work/tasks",
  projects: "/work/projects",
  meetings: "/work/meetings",
  employees: "/people/employees",
  chat: "/communication/chat",
  marketing: "/departments/marketing",
  it: "/departments/it",
  events: "/departments/events",
  careers: "/management/careers",
  services: "/management/services",
  vendors: "/management/vendors",
  files: "/files/repository",
  websites: "/services/websites",
  "api-ecosystem": "/services/api-ecosystem",
};

export const pageLabels: Record<SidebarPage, string> = {
  dashboard: "Dashboard",
  calendar: "Calendar",
  tasks: "Tasks",
  projects: "Projects",
  meetings: "Meetings",
  employees: "Employees",
  chat: "Messages",
  marketing: "Marketing",
  it: "IT",
  events: "Event Planning",
  careers: "Careers",
  services: "Services",
  vendors: "Vendors",
  files: "Files Repository",
  websites: "Websites",
  "api-ecosystem": "API Ecosystem",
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
  chat: IoChatbubbles,
  careers: FaBriefcase,
  services: MdMiscellaneousServices,
  vendors: FaHandshakeSimple,
  files: FaFolderOpen,
  websites: MdLanguage,
  "api-ecosystem": MdApi,
};

export const SIDEBAR_ADMIN_PAGES: readonly SidebarPage[] = [];

export function isSidebarAdminPage(page: SidebarPage) {
  return (SIDEBAR_ADMIN_PAGES as readonly SidebarPage[]).includes(page);
}
