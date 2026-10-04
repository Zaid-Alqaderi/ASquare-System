"use client";

import { useState } from "react";
import { WEBSITES_CONTENT } from "@/features/services/content";
import { presetDays } from "@/features/services/utils/availability-grid";
import {
  BOOKING_HORIZON_MAX,
  BOOKING_HORIZON_MIN,
  summarizeSchedule,
  type WebsiteDraft,
} from "@/features/services/utils/website-form";
import { Field, Section, inputClass, secondaryButtonClass } from "./ui";
import { WeeklyCalendar } from "./WeeklyCalendar";

const copy = WEBSITES_CONTENT.availability;

/** Common zones offered as suggestions; any IANA zone can still be typed. */
const ZONE_SUGGESTIONS = [
  "Asia/Amman",
  "Asia/Riyadh",
  "Asia/Dubai",
  "Africa/Cairo",
  "Europe/London",
  "Europe/Berlin",
  "America/New_York",
  "Etc/UTC",
];

const OFFICE_HOURS = { start: "09:00", end: "17:00" };

/** The one global weekly schedule, edited as a calendar. */
export function AvailabilitySection({
  draft,
  onChange,
}: {
  draft: WebsiteDraft;
  onChange: (patch: Partial<WebsiteDraft>) => void;
}) {
  const [showAllHours, setShowAllHours] = useState(false);
  const setDays = (days: WebsiteDraft["days"]) => onChange({ days });

  return (
    <Section
      title={copy.title}
      sub={copy.sub}
      action={
        <span
          className="text-xs text-muted"
          data-testid="website-schedule-summary"
        >
          {summarizeSchedule(draft.days)}
        </span>
      }
    >
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div className="w-full max-w-xs">
          <Field label={copy.timeZone} hint={copy.timeZoneHint}>
            {(id) => (
              <>
                <input
                  id={id}
                  list={`${id}-zones`}
                  value={draft.timeZoneId}
                  onChange={(event) =>
                    onChange({ timeZoneId: event.target.value })
                  }
                  className={inputClass}
                  data-testid="website-timezone"
                />
                <datalist id={`${id}-zones`}>
                  {ZONE_SUGGESTIONS.map((zone) => (
                    <option key={zone} value={zone} />
                  ))}
                </datalist>
              </>
            )}
          </Field>
        </div>

        <div className="w-full max-w-[12rem]">
          <Field label={copy.horizon} hint={copy.horizonHint}>
            {(id) => (
              <input
                id={id}
                type="number"
                inputMode="numeric"
                min={BOOKING_HORIZON_MIN}
                max={BOOKING_HORIZON_MAX}
                step={1}
                value={draft.bookingHorizonDays}
                onChange={(event) =>
                  onChange({ bookingHorizonDays: event.target.value })
                }
                className={inputClass}
                data-testid="website-booking-horizon"
              />
            )}
          </Field>
        </div>

        <div className="flex flex-wrap gap-2">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={() => setDays(presetDays([1, 2, 3, 4, 5], OFFICE_HOURS))}
          >
            {copy.presetWeekdays}
          </button>
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={() =>
              setDays(presetDays([0, 1, 2, 3, 4, 5, 6], OFFICE_HOURS))
            }
          >
            {copy.presetEveryDay}
          </button>
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={() => setDays(presetDays([], OFFICE_HOURS))}
          >
            {copy.clearAll}
          </button>
        </div>
      </div>

      <WeeklyCalendar
        days={draft.days}
        showAllHours={showAllHours}
        onChange={setDays}
      />

      <label className="flex items-center gap-2 text-xs text-muted">
        <input
          type="checkbox"
          checked={showAllHours}
          onChange={(event) => setShowAllHours(event.target.checked)}
        />
        {copy.showAllHours}
      </label>
    </Section>
  );
}
