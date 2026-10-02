import type { IconType } from "react-icons";
import { AiFillProject } from "react-icons/ai";
import { BsFillCalendarRangeFill } from "react-icons/bs";
import { FaBriefcase, FaFolderOpen, FaUserPlus } from "react-icons/fa6";
import {
  MdApi,
  MdArticle,
  MdLanguage,
  MdMiscellaneousServices,
  MdNoteAlt,
  MdStorefront,
  MdTask,
} from "react-icons/md";
import { RiDashboardHorizontalFill } from "react-icons/ri";
import { IoChatbubbles } from "react-icons/io5";
import { SiGooglemeet } from "react-icons/si";

export const SIDEBAR_NAV = [
  ["OVERVIEW", ["dashboard", "calendar"]],
  ["WORK", ["tasks", "projects", "meetings", "reports", "notes"]],
  ["PEOPLE", ["employment"]],
  ["COMMUNICATION", ["chat"]],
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
  meetings: "/work/meeting-details",
  reports: "/work/reports",
  notes: "/work/notes",
  chat: "/communication/chat",
  employment: "/employment-portal",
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
  meetings: "Meeting Details",
  reports: "Reports",
  notes: "Private Notes",
  chat: "Messages",
  employment: "Employment Portal",
  careers: "Careers",
  services: "Service Requests",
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
  meetings: SiGooglemeet,
  reports: MdArticle,
  notes: MdNoteAlt,
  chat: IoChatbubbles,
  employment: FaUserPlus,
  careers: FaBriefcase,
  services: MdMiscellaneousServices,
  vendors: MdStorefront,
  files: FaFolderOpen,
  websites: MdLanguage,
  "api-ecosystem": MdApi,
};

export const SIDEBAR_ADMIN_PAGES: readonly SidebarPage[] = [];

export function isSidebarAdminPage(page: SidebarPage) {
  return (SIDEBAR_ADMIN_PAGES as readonly SidebarPage[]).includes(page);
}
