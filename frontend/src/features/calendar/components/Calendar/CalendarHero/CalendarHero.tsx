import { FiCalendar, FiPlus } from "react-icons/fi";
import { CALENDAR_CONTENT } from "@/features/calendar/content";
import { CalendarSummary } from "./CalendarSummary";

interface CalendarHeroProps {
  totalEvents: number;
}

export default function CalendarHero({ totalEvents }: CalendarHeroProps) {
  const { hero, summary } = CALENDAR_CONTENT;

  return (
    <section className="overflow-hidden rounded-2xl border border-asquare-border bg-gradient-to-br from-asquare-secondary via-asquare-primary to-violet-700 p-6 text-on-primary shadow-card md:p-8">
      <div className="flex flex-wrap items-start justify-between gap-5">
        <div>
          <div className="mb-3 flex items-center gap-2 text-sm font-medium text-on-primary/80">
            <FiCalendar aria-hidden /> {hero.eyebrow}
          </div>
          <h2 className="text-2xl font-semibold tracking-tight md:text-3xl">
            {hero.title}
          </h2>
          <p className="mt-2 max-w-xl text-sm leading-6 text-on-primary/80">
            {hero.description}
          </p>
        </div>
        <button
          type="button"
          className="inline-flex min-h-11 items-center gap-2 rounded-xl bg-white px-4 py-2.5 text-sm font-semibold text-asquare-primary-700 shadow-sm transition-colors duration-200 hover:bg-asquare-primary-100"
        >
          <FiPlus aria-hidden /> {hero.createEvent}
        </button>
      </div>
      <div className="mt-7 grid gap-3 sm:grid-cols-3">
        <CalendarSummary
          label={summary.scheduled}
          value={`${totalEvents} ${summary.scheduledUnit}`}
        />
        <CalendarSummary
          label={summary.focusLabel}
          value={summary.focusValue}
        />
        <CalendarSummary
          label={summary.deadlineLabel}
          value={summary.deadlineValue}
        />
      </div>
    </section>
  );
}
