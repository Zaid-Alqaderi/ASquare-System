import { FiClock, FiUsers } from "react-icons/fi";
import type { CalendarEntryListItem } from "@/shared/lib/api";
import { getDepartmentColor } from "@/shared/helpers/department.helpers";
import { DASHBOARD_CONTENT } from "@/features/dashboard/content";
import {
  ENTRY_TYPE_LABEL,
  formatTimeOnly,
} from "@/features/calendar/components/Calendar/calendar.utils";
import { departmentKeyOf, meetingDayParts } from "@/features/dashboard/utils";

interface DashboardMeetingRowProps {
  meeting: CalendarEntryListItem;
  /** Headcount from the entry detail; undefined when it could not be read. */
  attendees?: number;
}

export default function DashboardMeetingRow({
  meeting,
  attendees,
}: DashboardMeetingRowProps) {
  const day = meetingDayParts(meeting);
  const departmentKey = departmentKeyOf(meeting.department?.id);
  const time = meeting.isAllDay
    ? DASHBOARD_CONTENT.meetings.allDay
    : `${formatTimeOnly(meeting.startsAt, meeting.timeZoneId)} – ${formatTimeOnly(meeting.endsAt, meeting.timeZoneId)}`;

  return (
    <li className="flex gap-3.5 py-4">
      <div
        className="w-11 shrink-0 self-start overflow-hidden rounded-lg border border-asquare-border bg-asquare-muted pb-1 text-center text-xs font-semibold text-asquare-primary"
        style={{
          borderTopColor: departmentKey
            ? getDepartmentColor(departmentKey)
            : "var(--asquare-accent)",
          borderTopWidth: 3,
        }}
      >
        <div className="pt-1 text-[10px] tracking-wider">
          {day?.month ?? "–"}
        </div>
        <div className="text-base tabular-nums">{day?.day ?? "–"}</div>
      </div>
      <div className="min-w-0">
        <p className="truncate font-medium">{meeting.title}</p>
        <p className="mt-1 text-xs text-muted">
          {ENTRY_TYPE_LABEL[meeting.entryType]}
        </p>
        <p className="mt-2 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-subtle">
          <span className="inline-flex items-center gap-1.5">
            <FiClock aria-hidden /> {time}
          </span>
          {attendees !== undefined && (
            <span className="inline-flex items-center gap-1.5">
              <FiUsers aria-hidden /> {attendees}{" "}
              {DASHBOARD_CONTENT.meetings.attendees}
            </span>
          )}
        </p>
      </div>
    </li>
  );
}
