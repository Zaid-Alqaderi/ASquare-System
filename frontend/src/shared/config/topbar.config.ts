import type { IconType } from "react-icons";
import {
  MdCheckCircleOutline,
  MdEvent,
  MdFolderOpen,
  MdPersonOutline,
  MdStorefront,
} from "react-icons/md";

import {
  meetings,
  projects,
  tasks,
  users,
  vendors,
} from "@/shared/data/mock-data";
import type { PlatformKind, SearchItem, SearchKind } from "@/shared/types";

export const SEARCH_RECENT_LIMIT = 6;

export const SEARCH_SHORTCUT_HINT: Record<
  PlatformKind,
  { modifier: string; key: string; joiner: string; keys: string }
> = {
  apple: { modifier: "⌘", key: "K", joiner: "", keys: "Meta+K" },
  windows: { modifier: "Win", key: "K", joiner: "+", keys: "Meta+K Control+K" },
  other: { modifier: "Ctrl", key: "K", joiner: "+", keys: "Control+K" },
};

export const SEARCH_META: Record<SearchKind, { Icon: IconType; chip: string }> =
  {
    Task: {
      Icon: MdCheckCircleOutline,
      chip: "bg-asquare-success/15 text-asquare-success",
    },
    Project: {
      Icon: MdFolderOpen,
      chip: "bg-asquare-primary/15 text-asquare-primary",
    },
    Employee: {
      Icon: MdPersonOutline,
      chip: "bg-asquare-tertiary/55 text-on-tertiary",
    },
    Meeting: {
      Icon: MdEvent,
      chip: "bg-asquare-accent/15 text-asquare-accent",
    },
    Vendor: {
      Icon: MdStorefront,
      chip: "bg-asquare-secondary text-on-secondary",
    },
  };

export const SEARCH_CATALOG: SearchItem[] = [
  ...tasks.map((x) => ({
    id: x.id,
    type: "Task" as const,
    name: x.title,
    href: "/work/tasks",
  })),
  ...projects.map((x) => ({
    id: x.id,
    type: "Project" as const,
    name: x.name,
    href: "/work/projects",
  })),
  ...users.map((x) => ({
    id: x.id,
    type: "Employee" as const,
    name: x.name,
    href: "/people/employees",
  })),
  ...meetings.map((x) => ({
    id: x.id,
    type: "Meeting" as const,
    name: x.title,
    href: "/work/meetings",
  })),
  ...vendors.map((x) => ({
    id: x.id,
    type: "Vendor" as const,
    name: x.name,
    href: "/management/vendors",
  })),
];
