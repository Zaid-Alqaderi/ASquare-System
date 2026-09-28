import type { BadgeTone } from "@/shared/components/ui";
import type { ProjectMemberRole, ProjectStatus } from "@/shared/lib/api";

export interface ProjectTabDef {
  id: string;
  label: string;
}

export const PROJECT_TABS: readonly ProjectTabDef[] = [
  { id: "overview", label: "Overview" },
  { id: "board", label: "Board" },
  { id: "docs", label: "Docs" },
  { id: "files", label: "Files" },
  { id: "calendar", label: "Calendar" },
  { id: "members", label: "Members" },
] as const;

export const DEFAULT_PROJECT_TAB = PROJECT_TABS[0].id;

export const PROJECT_STATUS_LABEL: Record<ProjectStatus, string> = {
  Planning: "Planning",
  Active: "Active",
  OnHold: "On Hold",
  Completed: "Completed",
  Cancelled: "Cancelled",
};

export const PROJECT_STATUS_TONE: Record<ProjectStatus, BadgeTone> = {
  Planning: "slate",
  Active: "teal",
  OnHold: "amber",
  Completed: "green",
  Cancelled: "red",
};

export const PROJECT_MEMBER_ROLE_LABEL: Record<ProjectMemberRole, string> = {
  Manager: "Manager",
  Member: "Member",
  Viewer: "Viewer",
};

/** How many avatars the header shows before collapsing the rest into "+N". */
export const HEADER_AVATAR_STACK_MAX = 5;
