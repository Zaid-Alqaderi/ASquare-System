import { FiClock, FiMapPin, FiUsers } from "react-icons/fi";
import { Badge } from "@/shared/components/ui";
import {
  getDepartmentColor,
  getDepartmentName,
} from "@/shared/helpers/department.helpers";
import type { CalendarEvent } from "@/features/calendar/types";
import { CalendarEventInfo } from "./CalendarEventInfo";

interface CalendarEventCardProps {
  event: CalendarEvent;
}

export default function CalendarEventCard({ event }: CalendarEventCardProps) {
  const color = getDepartmentColor(event.department);

  return (
    <article
      className="border-l-4 p-5 transition-colors duration-200 hover:bg-asquare-muted/50"
      style={{ borderLeftColor: color }}
    >
      <div className="flex items-start justify-between gap-3">
        <p className="font-semibold leading-snug text-primary">{event.title}</p>
        <Badge tone="violet">{event.type}</Badge>
      </div>
      <p className="mt-1.5 flex items-center gap-2 text-xs font-medium text-muted">
        <span
          aria-hidden
          className="h-2 w-2 rounded-full"
          style={{ background: color }}
        />
        {getDepartmentName(event.department)}
      </p>
      <ul className="mt-4 space-y-2.5 text-xs text-primary">
        <CalendarEventInfo icon={<FiClock />} text={event.time} />
        <CalendarEventInfo icon={<FiUsers />} text={event.attendees} />
        <CalendarEventInfo icon={<FiMapPin />} text={event.location} />
      </ul>
    </article>
  );
}
