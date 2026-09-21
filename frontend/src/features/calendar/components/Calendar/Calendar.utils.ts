import type { CalendarEvent, CalendarTeamFilter } from "./Calendar.types";

export function filterEventsByTeam(
  events: CalendarEvent[],
  team: CalendarTeamFilter,
): CalendarEvent[] {
  return team === "all"
    ? events
    : events.filter((event) => event.department === team);
}

export function getEventsForDay(
  events: CalendarEvent[],
  day: number,
): CalendarEvent[] {
  return events.filter((event) => event.day === day);
}
