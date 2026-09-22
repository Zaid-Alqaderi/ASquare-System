import { FiCalendar } from "react-icons/fi";
import { Panel } from "@/shared/components/ui";
import { CALENDAR_CONTENT } from "@/features/calendar/content";
import { MONTH_LABEL } from "@/features/calendar/config";
import type { CalendarEvent } from "@/features/calendar/types";
import { CalendarEventCard } from "./CalendarEventCard";

interface CalendarScheduleProps {
  day: number;
  events: CalendarEvent[];
}

export default function CalendarSchedule({
  day,
  events,
}: CalendarScheduleProps) {
  const { schedule } = CALENDAR_CONTENT;
  const sub = events.length
    ? `${events.length} scheduled item${events.length > 1 ? "s" : ""}`
    : schedule.empty;

  return (
    <Panel title={`${day} ${MONTH_LABEL}`} sub={sub}>
      <div className="divide-y divide-asquare-border border-t border-asquare-border">
        {events.length ? (
          events.map((event) => (
            <CalendarEventCard key={event.id} event={event} />
          ))
        ) : (
          <div className="p-10 text-center">
            <span className="mx-auto grid h-12 w-12 place-items-center rounded-full bg-asquare-muted text-xl text-asquare-primary">
              <FiCalendar aria-hidden />
            </span>
            <p className="mt-3 text-sm font-medium text-primary">
              {schedule.emptyTitle}
            </p>
            <p className="mt-1 text-xs text-muted">
              {schedule.emptyDescription}
            </p>
          </div>
        )}
      </div>
    </Panel>
  );
}
