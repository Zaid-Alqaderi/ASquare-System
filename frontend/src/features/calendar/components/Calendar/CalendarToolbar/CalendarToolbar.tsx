import { FiChevronLeft, FiChevronRight, FiFilter } from "react-icons/fi";
import { CALENDAR_CONTENT } from "@/features/calendar/content";
import { CalendarIconButton } from "./CalendarIconButton";

export default function CalendarToolbar() {
  const { panel } = CALENDAR_CONTENT;

  return (
    <div className="flex flex-wrap items-center justify-between gap-3">
      <div className="flex items-center gap-2">
        <CalendarIconButton label={panel.previousMonth}>
          <FiChevronLeft />
        </CalendarIconButton>
        <CalendarIconButton label={panel.nextMonth}>
          <FiChevronRight />
        </CalendarIconButton>
        <button
          type="button"
          className="ml-1 h-10 rounded-lg border border-asquare-border bg-asquare-muted px-4 text-xs font-semibold text-primary transition-colors duration-200 hover:border-asquare-border-strong"
        >
          {panel.today}
        </button>
      </div>
      <div
        aria-hidden
        className="flex items-center gap-2 text-xs font-medium text-muted"
      >
        <FiFilter className="text-asquare-primary" /> {panel.filterLabel}
      </div>
    </div>
  );
}
