"use client";

import { useMemo, useState } from "react";
import { DEFAULT_SELECTED_DAY } from "../config";
import { CALENDAR_EVENTS } from "../data";
import type { CalendarTeamFilter } from "../types";
import { filterEventsByTeam, getEventsForDay } from "../utils";

/** Selected day and team filter state for the calendar page. */
export function useCalendarView() {
  const [selectedDay, setSelectedDay] = useState(DEFAULT_SELECTED_DAY);
  const [activeTeam, setActiveTeam] = useState<CalendarTeamFilter>("all");

  const visibleEvents = useMemo(
    () => filterEventsByTeam(CALENDAR_EVENTS, activeTeam),
    [activeTeam],
  );
  const selectedEvents = useMemo(
    () => getEventsForDay(visibleEvents, selectedDay),
    [visibleEvents, selectedDay],
  );

  return {
    selectedDay,
    setSelectedDay,
    activeTeam,
    setActiveTeam,
    visibleEvents,
    selectedEvents,
    totalEvents: CALENDAR_EVENTS.length,
  };
}
