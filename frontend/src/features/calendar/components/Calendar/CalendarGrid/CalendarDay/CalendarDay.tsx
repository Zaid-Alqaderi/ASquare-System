import { getDepartmentColor } from "@/shared/helpers/department.helpers";
import { MAX_EVENTS_PER_DAY_CELL } from "@/features/calendar/config";
import { MONTH_LABEL } from "@/features/calendar/config";
import type { CalendarEvent } from "@/features/calendar/types";
import { getEventsForDay } from "@/features/calendar/utils";
import { isValidDay } from "@/features/calendar/utils";

interface CalendarDayProps {
  day: number;
  selectedDay: number;
  events: CalendarEvent[];
  onSelect: (day: number) => void;
}

const CELL =
  "min-h-24 border-b border-r border-asquare-border p-2 last:border-r-0 sm:min-h-28";

export default function CalendarDay({
  day,
  selectedDay,
  events,
  onSelect,
}: CalendarDayProps) {
  if (!isValidDay(day)) {
    return <div aria-hidden className={`${CELL} bg-asquare-muted/30`} />;
  }

  const dayEvents = getEventsForDay(events, day);
  const selected = selectedDay === day;
  const hiddenCount = dayEvents.length - MAX_EVENTS_PER_DAY_CELL;
  const count = dayEvents.length;

  return (
    <button
      type="button"
      onClick={() => onSelect(day)}
      aria-pressed={selected}
      aria-label={`${day} ${MONTH_LABEL}, ${count} scheduled item${count === 1 ? "" : "s"}`}
      className={`${CELL} flex flex-col items-stretch text-left transition-colors duration-200 focus-visible:z-10 focus-visible:ring-inset focus-visible:ring-offset-0 ${selected ? "bg-asquare-primary/10 ring-2 ring-inset ring-asquare-primary" : "hover:bg-asquare-muted/60"}`}
    >
      <span
        className={`grid h-7 w-7 place-items-center rounded-full text-xs font-semibold tabular-nums ${selected ? "bg-asquare-primary text-on-primary" : "text-primary"}`}
      >
        {day}
      </span>
      {count > 0 && (
        <span className="mt-2 flex flex-col gap-1">
          {dayEvents.slice(0, MAX_EVENTS_PER_DAY_CELL).map((event) => {
            const color = getDepartmentColor(event.department);
            return (
              <span
                key={event.id}
                className="truncate rounded-md py-0.5 pl-1.5 pr-1 text-[10px] font-medium leading-4 text-primary"
                style={{
                  background: `color-mix(in srgb, ${color} 18%, transparent)`,
                  borderLeft: `3px solid ${color}`,
                }}
              >
                {event.title}
              </span>
            );
          })}
          {hiddenCount > 0 && (
            <span className="pl-1 text-[10px] font-semibold text-asquare-primary">
              +{hiddenCount} more
            </span>
          )}
        </span>
      )}
    </button>
  );
}
