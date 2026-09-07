"use client";

import { useMemo, useState, type ReactNode } from "react";
import {
  FiCalendar,
  FiChevronLeft,
  FiChevronRight,
  FiClock,
  FiFilter,
  FiMapPin,
  FiPlus,
  FiUsers,
} from "react-icons/fi";
import { Panel } from "@/shared/components/ui";
import type { DepartmentId } from "@/shared/types";
import { PageIcon } from "../PageIcon";

type CalendarEvent = {
  id: string;
  day: number;
  title: string;
  time: string;
  type: string;
  department: DepartmentId;
  attendees: string;
  location: string;
  color: string;
};

const weekDays = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
const departmentNames: Record<DepartmentId, string> = {
  marketing: "Marketing",
  it: "IT",
  events: "Event Planning",
};
const events: CalendarEvent[] = [
  {
    id: "MET-22",
    day: 1,
    title: "Brand campaign alignment",
    time: "10:30 AM – 11:15 AM",
    type: "Department meeting",
    department: "marketing",
    attendees: "7 participants",
    location: "Marketing room",
    color: "bg-rose-500",
  },
  {
    id: "MET-23",
    day: 1,
    title: "Client Portal design review",
    time: "2:00 PM – 3:00 PM",
    type: "Project meeting",
    department: "it",
    attendees: "5 participants",
    location: "Google Meet",
    color: "bg-violet-500",
  },
  {
    id: "MET-24",
    day: 3,
    title: "Venue walkthrough",
    time: "9:00 AM – 11:00 AM",
    type: "On-site meeting",
    department: "events",
    attendees: "4 participants",
    location: "Amman Tech Summit venue",
    color: "bg-orange-500",
  },
  {
    id: "MET-25",
    day: 6,
    title: "Website modules review",
    time: "12:00 PM – 12:45 PM",
    type: "Admin meeting",
    department: "it",
    attendees: "3 participants",
    location: "Google Meet",
    color: "bg-rose-500",
  },
  {
    id: "TSK-1071",
    day: 6,
    title: "Social content calendar due",
    time: "4:00 PM",
    type: "Task deadline",
    department: "marketing",
    attendees: "Owner: Lina Ayyad",
    location: "Marketing workspace",
    color: "bg-asquare-muted0",
  },
  {
    id: "MET-26",
    day: 10,
    title: "Supplier coordination",
    time: "11:00 AM – 11:30 AM",
    type: "Vendor call",
    department: "events",
    attendees: "4 participants",
    location: "Zoom",
    color: "bg-orange-500",
  },
];

export function CalendarPage() {
  const [selectedDay, setSelectedDay] = useState(6);
  const [activeDepartment, setActiveDepartment] = useState<
    DepartmentId | "all"
  >("all");
  const visibleEvents = useMemo(
    () =>
      events.filter(
        (event) =>
          activeDepartment === "all" || event.department === activeDepartment,
      ),
    [activeDepartment],
  );
  const selectedEvents = visibleEvents.filter(
    (event) => event.day === selectedDay,
  );
  const cells = Array.from({ length: 35 }, (_, index) => index - 1);

  return (
    <div className="space-y-6">
      <section className="overflow-hidden rounded-2xl border border-asquare-border bg-gradient-to-br from-asquare-secondary via-asquare-primary to-violet-700 p-6 text-on-primary shadow-lg shadow-card transition-all duration-300 hover:-translate-y-1 hover:shadow-2xl md:p-8">
        <div className="flex flex-wrap items-start justify-between gap-5">
          <div>
            <div className="mb-3 flex items-center gap-2 text-sm font-medium text-on-primary/75">
              <FiCalendar /> Planning workspace
            </div>
            <h2 className="text-2xl font-semibold tracking-tight md:text-3xl">
              September 2026
            </h2>
            <p className="mt-2 max-w-xl text-sm leading-6 text-on-primary/75">
              Stay on top of meetings, delivery dates, and event milestones from
              one clear calendar.
            </p>
          </div>
          <button className="inline-flex items-center gap-2 rounded-xl bg-asquare-panel px-4 py-2.5 text-sm font-semibold text-asquare-primary shadow-sm transition hover:bg-asquare-muted">
            <FiPlus /> Create event
          </button>
        </div>
        <div className="mt-7 grid gap-3 sm:grid-cols-3">
          <Summary
            label="Scheduled this month"
            value={`${events.length} items`}
          />
          <Summary label="Today's focus" value="2 meetings" />
          <Summary label="Next deadline" value="Sep 06" />
        </div>
      </section>

      <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_360px]">
        <Panel
          title={
            <span className="flex items-center gap-2">
              <PageIcon page="calendar" className="text-lg" />
              Calendar
            </span>
          }
          sub="Choose a date to see its schedule."
        >
          <div className="space-y-5 p-4 sm:p-5">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div className="flex items-center gap-2">
                <IconButton label="Previous month">
                  <FiChevronLeft />
                </IconButton>
                <IconButton label="Next month">
                  <FiChevronRight />
                </IconButton>
                <button
                  type="button"
                  className="ml-1 rounded-lg bg-asquare-muted px-3 py-2 text-xs font-semibold text-primary transition hover:bg-asquare-input"
                >
                  Today
                </button>
              </div>
              <div className="flex items-center gap-2 text-xs text-muted">
                <FiFilter className="text-asquare-primary" /> Filter by team
              </div>
            </div>
            <div className="flex flex-wrap gap-2">
              {(["all", "marketing", "it", "events"] as const).map(
                (department) => (
                  <button
                    type="button"
                    key={department}
                    onClick={() => setActiveDepartment(department)}
                    className={`rounded-full px-3 py-1.5 text-xs font-semibold transition ${activeDepartment === department ? "bg-asquare-secondary text-on-primary shadow-sm" : "bg-asquare-muted text-primary hover:bg-asquare-muted hover:text-asquare-primary"}`}
                  >
                    {department === "all"
                      ? "All teams"
                      : departmentNames[department]}
                  </button>
                ),
              )}
            </div>
            <div className="overflow-x-auto">
              <div className="min-w-[630px] overflow-hidden rounded-xl border border-asquare-border">
                <div className="grid grid-cols-7 bg-asquare-muted">
                  {weekDays.map((day) => (
                    <div
                      key={day}
                      className="border-b border-r border-asquare-border px-2 py-3 text-center text-[10px] font-bold uppercase tracking-wider text-subtle last:border-r-0"
                    >
                      {day}
                    </div>
                  ))}
                </div>
                <div className="grid grid-cols-7">
                  {cells.map((day, index) => (
                    <CalendarDay
                      key={index}
                      day={day}
                      selectedDay={selectedDay}
                      events={visibleEvents}
                      onSelect={setSelectedDay}
                    />
                  ))}
                </div>
              </div>
            </div>
            <div className="flex flex-wrap gap-x-5 gap-y-2 text-xs text-muted">
              <Legend page="meetings" label="Meetings" />
              <Legend page="tasks" label="Deadlines" />
              <Legend page="events" label="Events" />
            </div>
          </div>
        </Panel>

        <Panel
          title={`${selectedDay} September`}
          sub={
            selectedEvents.length
              ? `${selectedEvents.length} scheduled item${selectedEvents.length > 1 ? "s" : ""}`
              : "No scheduled items"
          }
        >
          <div className="divide-y divide-asquare-border">
            {selectedEvents.length ? (
              selectedEvents.map((event) => (
                <article
                  key={event.id}
                  className="p-5 transition hover:bg-asquare-muted"
                >
                  <div className="flex gap-3">
                    <PageIcon page={event.department} className="mt-1 text-lg" />
                    <div className="min-w-0">
                      <p className="font-semibold text-primary">
                        {event.title}
                      </p>
                      <p className="mt-1 text-xs text-muted">
                        {event.type}
                      </p>
                    </div>
                  </div>
                  <dl className="mt-5 space-y-3 pl-6 text-xs text-primary">
                    <Info icon={<FiClock />} text={event.time} />
                    <Info icon={<FiUsers />} text={event.attendees} />
                    <Info icon={<FiMapPin />} text={event.location} />
                    <div className="flex items-center">
                      <PageIcon page={event.department} className="mr-2 text-sm" />
                      {departmentNames[event.department]}
                    </div>
                  </dl>
                </article>
              ))
            ) : (
              <div className="p-8 text-center">
                <FiCalendar className="mx-auto text-2xl text-subtle" />
                <p className="mt-3 text-sm font-medium text-primary">
                  Nothing planned
                </p>
                <p className="mt-1 text-xs text-subtle">
                  Choose another date or create a new event.
                </p>
              </div>
            )}
          </div>
        </Panel>
      </div>
    </div>
  );
}

function Summary({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl bg-asquare-surface p-3 backdrop-blur">
      <p className="text-xs text-on-primary/65">{label}</p>
      <p className="mt-1 text-xl font-semibold">{value}</p>
    </div>
  );
}
function IconButton({
  children,
  label,
}: {
  children: ReactNode;
  label: string;
}) {
  return (
    <button
      type="button"
      aria-label={label}
      className="grid h-9 w-9 place-items-center rounded-lg border border-asquare-border text-primary transition hover:border-asquare-border-strong hover:bg-asquare-muted hover:text-asquare-primary"
    >
      {children}
    </button>
  );
}
function Legend({ page, label }: { page: string; label: string }) {
  return (
    <span className="flex items-center gap-1.5">
      <PageIcon page={page} className="text-base" />
      {label}
    </span>
  );
}
function Info({ icon, text }: { icon: ReactNode; text: string }) {
  return (
    <div className="flex items-center gap-2">
      <span className="text-subtle">{icon}</span>
      <span>{text}</span>
    </div>
  );
}
function CalendarDay({
  day,
  selectedDay,
  events: daySource,
  onSelect,
}: {
  day: number;
  selectedDay: number;
  events: CalendarEvent[];
  onSelect: (day: number) => void;
}) {
  const valid = day > 0 && day <= 30;
  const dayEvents = daySource.filter((event) => event.day === day);
  const selected = selectedDay === day;
  return (
    <button
      type="button"
      disabled={!valid}
      onClick={() => onSelect(day)}
      className={`min-h-24 border-b border-r border-asquare-border p-2.5 text-left transition last:border-r-0 ${!valid ? "bg-asquare-muted/60" : "hover:bg-asquare-muted/60"} ${selected ? "bg-asquare-muted ring-2 ring-inset ring-asquare-ring" : ""}`}
    >
      <span
        className={`grid h-7 w-7 place-items-center rounded-full text-xs font-semibold ${selected ? "bg-asquare-secondary text-on-primary" : "text-primary"}`}
      >
        {valid ? day : ""}
      </span>
      {dayEvents.length > 0 && (
        <div className="mt-3 space-y-1.5">
          {dayEvents.slice(0, 2).map((event) => (
            <span
              key={event.id}
              className="flex items-center gap-1.5 truncate text-[10px] font-medium text-primary"
            >
              <PageIcon page={event.department} className="text-sm" />
              {event.title}
            </span>
          ))}
          {dayEvents.length > 2 && (
            <span className="text-[10px] font-semibold text-asquare-primary">
              +{dayEvents.length - 2} more
            </span>
          )}
        </div>
      )}
    </button>
  );
}
