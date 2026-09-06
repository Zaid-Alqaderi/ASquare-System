import { AiFillProject } from "react-icons/ai";
import { BsFillCalendarRangeFill } from "react-icons/bs";
import { FaBriefcase, FaFolderOpen, FaHandshakeSimple, FaPeopleGroup } from "react-icons/fa6";
import { FaTheaterMasks } from "react-icons/fa";
import { LuTrendingUpDown } from "react-icons/lu";
import { MdAttachMoney, MdComputer, MdGroups, MdMiscellaneousServices, MdTask, MdWeb, MdWebAsset } from "react-icons/md";
import { RiDashboardHorizontalFill } from "react-icons/ri";
import { SiGooglemeet } from "react-icons/si";
import type { ReactNode } from "react";

const pageIcons: Record<string, ReactNode> = {
  dashboard: <RiDashboardHorizontalFill />,
  calendar: <BsFillCalendarRangeFill />,
  tasks: <MdTask />,
  projects: <AiFillProject />,
  meetings: <SiGooglemeet />,
  employees: <FaPeopleGroup />,
  marketing: <LuTrendingUpDown />,
  it: <MdComputer />,
  events: <FaTheaterMasks />,
  careers: <FaBriefcase />,
  services: <MdMiscellaneousServices />,
  vendors: <FaHandshakeSimple />,
  budget: <MdAttachMoney />,
  monitoring: <MdGroups />,
  files: <FaFolderOpen />,
  content: <MdWebAsset />,
  "website-management": <MdWeb />,
};

export function PageIcon({ page, className = "" }: { page: string; className?: string }) {
  return <span className={`inline-flex shrink-0 items-center text-brand-700 ${className}`}>{pageIcons[page]}</span>;
}
