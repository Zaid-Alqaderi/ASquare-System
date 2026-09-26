import { FiClock, FiUsers } from "react-icons/fi";
import type { Meeting } from "@/features/work";
import { getDepartmentColor } from "@/shared/helpers/department.helpers";
import { DASHBOARD_CONTENT } from "@/features/dashboard/content";
import { getMeetingDayLabel } from "@/features/dashboard/utils";

interface DashboardMeetingRowProps {
  meeting: Meeting;
}

export default function DashboardMeetingRow({
  meeting,
}: DashboardMeetingRowProps) {
  return (
    <li className="flex gap-3.5 py-4">
      <div
        className="w-11 shrink-0 self-start overflow-hidden rounded-lg border border-asquare-border bg-asquare-muted pb-1 text-center text-xs font-semibold text-asquare-primary"
        style={{ borderTopColor: getDepartmentColor(meeting.department), borderTopWidth: 3 }}
      >
        <div className="pt-1 text-[10px] tracking-wider">
          {DASHBOARD_CONTENT.meetings.month}
        </div>
        <div className="text-base tabular-nums">
          {getMeetingDayLabel(meeting.date)}
        </div>
      </div>
      <div className="min-w-0">
        <p className="truncate font-medium">{meeting.title}</p>
        <p className="mt-1 text-xs text-muted">{meeting.type}</p>
        <p className="mt-2 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-subtle">
          <span className="inline-flex items-center gap-1.5">
            <FiClock aria-hidden /> {meeting.time}
          </span>
          <span className="inline-flex items-center gap-1.5">
            <FiUsers aria-hidden /> {meeting.attendees}{" "}
            {DASHBOARD_CONTENT.meetings.attendees}
          </span>
        </p>
      </div>
    </li>
  );
}
