import { getDepartmentColor, getDepartmentName } from "@/shared/helpers/department.helpers";
import { TEAM_FILTERS } from "@/features/calendar/config";
import { CALENDAR_CONTENT } from "@/features/calendar/content";
import type { CalendarTeamFilter as TeamFilter } from "@/features/calendar/types";

interface CalendarTeamFilterProps {
  active: TeamFilter;
  onChange: (team: TeamFilter) => void;
}

export default function CalendarTeamFilter({
  active,
  onChange,
}: CalendarTeamFilterProps) {
  return (
    <div
      role="group"
      aria-label={CALENDAR_CONTENT.panel.filterLabel}
      className="flex flex-wrap gap-2"
    >
      {TEAM_FILTERS.map((team) => {
        const selected = active === team;
        return (
          <button
            type="button"
            key={team}
            onClick={() => onChange(team)}
            aria-pressed={selected}
            className={`inline-flex min-h-9 items-center gap-2 rounded-full border px-3.5 py-1.5 text-xs font-semibold transition-colors duration-200 ${selected ? "border-asquare-primary bg-asquare-primary text-on-primary shadow-sm" : "border-asquare-border bg-asquare-muted text-primary hover:border-asquare-border-strong"}`}
          >
            {team !== "all" && (
              <span
                aria-hidden
                className="h-2 w-2 rounded-full ring-1 ring-white/40"
                style={{ background: getDepartmentColor(team) }}
              />
            )}
            {team === "all"
              ? CALENDAR_CONTENT.panel.allTeams
              : getDepartmentName(team)}
          </button>
        );
      })}
    </div>
  );
}
