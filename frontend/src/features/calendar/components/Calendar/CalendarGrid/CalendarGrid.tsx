import { WEEK_DAYS } from "@/features/calendar/config";
import type { CalendarEvent } from "@/features/calendar/types";
import { buildCalendarCells } from "@/features/calendar/utils";
import { CalendarDay } from "./CalendarDay";

interface CalendarGridProps {
  selectedDay: number;
  events: CalendarEvent[];
  onSelectDay: (day: number) => void;
}

export default function CalendarGrid({
  selectedDay,
  events,
  onSelectDay,
}: CalendarGridProps) {
  return (
    <div className="overflow-x-auto">
      <div className="min-w-[630px] overflow-hidden rounded-xl border border-asquare-border">
        <div className="grid grid-cols-7 bg-asquare-muted">
          {WEEK_DAYS.map((day) => (
            <div
              key={day}
              className="border-b border-r border-asquare-border px-2 py-2.5 text-center text-[11px] font-semibold uppercase tracking-wider text-muted last:border-r-0"
            >
              {day}
            </div>
          ))}
        </div>
        <div className="grid grid-cols-7 [&>*:nth-last-child(-n+7)]:border-b-0">
          {buildCalendarCells().map((day, index) => (
            <CalendarDay
              key={index}
              day={day}
              selectedDay={selectedDay}
              events={events}
              onSelect={onSelectDay}
            />
          ))}
        </div>
      </div>
    </div>
  );
}
