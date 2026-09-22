import type { DepartmentId } from "@/shared/types";

export interface CalendarEvent {
  id: string;
  day: number;
  title: string;
  time: string;
  type: string;
  department: DepartmentId;
  attendees: string;
  location: string;
}

export type CalendarTeamFilter = DepartmentId | "all";
