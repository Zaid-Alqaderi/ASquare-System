import { MEETING_FILTERS } from "./MeetingsFilters.config";

export default function MeetingsFilters() {
  return (
    <div className="mb-5 flex gap-2">
      {MEETING_FILTERS.map((filter, index) => (
        <button
          key={filter}
          className={
            index === 0
              ? "rounded-lg bg-asquare-secondary px-3 py-2 text-xs font-semibold text-on-primary"
              : "rounded-lg border px-3 py-2 text-xs"
          }
        >
          {filter}
        </button>
      ))}
    </div>
  );
}
