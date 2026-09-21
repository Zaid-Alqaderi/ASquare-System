import type { DepartmentId } from "@/shared/types";

export type MeetingStatus = "Upcoming" | "Completed" | "Cancelled";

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
