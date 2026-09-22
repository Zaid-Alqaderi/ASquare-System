import { departments } from "@/shared/config/departments.config";
import { CALENDAR_CONTENT } from "@/features/calendar/content";

export default function CalendarLegend() {
  return (
    <ul
      aria-label={CALENDAR_CONTENT.legendLabel}
      className="flex flex-wrap gap-x-5 gap-y-2 text-xs text-muted"
    >
      {departments.map((department) => (
        <li key={department.id} className="flex items-center gap-2">
          <span
            aria-hidden
            className="h-2.5 w-2.5 rounded-full"
            style={{ background: department.color }}
          />
          {department.name}
        </li>
      ))}
    </ul>
  );
}
