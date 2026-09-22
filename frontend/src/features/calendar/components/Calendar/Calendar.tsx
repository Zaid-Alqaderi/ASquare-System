"use client";

import { PageTitle, Panel } from "@/shared/components/ui";
import { CALENDAR_CONTENT } from "@/features/calendar/content";
import { useCalendarView } from "@/features/calendar/hooks";
import { CalendarGrid } from "./CalendarGrid";
import { CalendarHero } from "./CalendarHero";
import { CalendarLegend } from "./CalendarLegend";
import { CalendarSchedule } from "./CalendarSchedule";
import { CalendarTeamFilter } from "./CalendarTeamFilter";
import { CalendarToolbar } from "./CalendarToolbar";

export default function Calendar() {
  const {
    selectedDay,
    setSelectedDay,
    activeTeam,
    setActiveTeam,
    visibleEvents,
    selectedEvents,
    totalEvents,
  } = useCalendarView();
  const { panel } = CALENDAR_CONTENT;

  return (
    <div className="space-y-6">
      <CalendarHero totalEvents={totalEvents} />
      <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_360px]">
        <Panel
          title={<PageTitle page="calendar">{panel.title}</PageTitle>}
          sub={panel.sub}
        >
          <div className="space-y-5 p-4 sm:p-5">
            <CalendarToolbar />
            <CalendarTeamFilter active={activeTeam} onChange={setActiveTeam} />
            <CalendarGrid
              selectedDay={selectedDay}
              events={visibleEvents}
              onSelectDay={setSelectedDay}
            />
            <CalendarLegend />
          </div>
        </Panel>
        <div className="xl:sticky xl:top-24 xl:self-start">
          <CalendarSchedule day={selectedDay} events={selectedEvents} />
        </div>
      </div>
    </div>
  );
}
