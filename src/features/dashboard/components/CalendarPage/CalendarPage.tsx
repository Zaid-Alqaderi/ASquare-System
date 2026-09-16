"use client";

import { useEffect, useMemo, useState, type ReactNode } from "react";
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

const calendarEntryTypes = [
  "DepartmentMeeting",
  "EventDate",
  "Project",
  "ClientMeeting",
  "OnSiteMeeting",
] as const;
type CalendarEntryType = (typeof calendarEntryTypes)[number];

const weekDays = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
const departmentNames: Record<DepartmentId, string> = {
  marketing: "Marketing",
  it: "IT",
  events: "Event Planning",
};
const initialEvents: CalendarEvent[] = [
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
    color: "bg-brand-500",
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

export function CalendarPage({ onCreateEvent }: { onCreateEvent?: () => void }) {
  const [selectedDay, setSelectedDay] = useState(6);
  const [monthOffset, setMonthOffset] = useState(0);
  const [calendarEvents, setCalendarEvents] = useState<CalendarEvent[]>(initialEvents);
  const [showCreateMeeting, setShowCreateMeeting] = useState(false);
  const [newMeeting, setNewMeeting] = useState({
    title: '',
    date: '6',
    time: '2:00 PM - 3:00 PM',
    type: 'Project' as CalendarEntryType,
    department: 'marketing' as DepartmentId,
    attendees: '5 participants',
    location: 'Google Meet'
  });

  useEffect(() => {
    if (new URLSearchParams(window.location.search).get('create') !== '1') return;
    setShowCreateMeeting(true);
    window.history.replaceState(null, '', '/calendar');
  }, []);
  const [activeDepartment, setActiveDepartment] = useState<
    DepartmentId | "all"
  >("all");
  const visibleEvents = useMemo(
    () =>
      calendarEvents.filter(
        (event) =>
          activeDepartment === "all" || event.department === activeDepartment,
      ),
    [activeDepartment, calendarEvents],
  );
  const currentMonth = new Date(2026, 8 + monthOffset, 1);
  const daysInMonth = new Date(
    currentMonth.getFullYear(),
    currentMonth.getMonth() + 1,
    0,
  ).getDate();
  const monthEvents = monthOffset === 0 ? visibleEvents : [];
  const selectedEvents = visibleEvents.filter(
    (event) => monthEvents.includes(event) && event.day === selectedDay,
  );
  const cells = Array.from(
    { length: 42 },
    (_, index) => index - currentMonth.getDay() + 1,
  ).map((day) => (day > 0 && day <= daysInMonth ? day : 0));

  return (
    <div className="space-y-6">
      <section className="overflow-hidden rounded-2xl border border-brand-100 bg-gradient-to-br from-brand-700 via-brand-600 to-violet-700 p-6 text-white shadow-lg shadow-brand-100 transition-all duration-300 hover:-translate-y-1 hover:shadow-2xl md:p-8">
        <div className="flex flex-wrap items-start justify-between gap-5">
          <div>
            <div className="mb-3 flex items-center gap-2 text-sm font-medium text-white/75">
              <FiCalendar /> Planning workspace
            </div>
            <h2 className="text-2xl font-semibold tracking-tight md:text-3xl">
              {currentMonth.toLocaleDateString("en-US", {
                month: "long",
                year: "numeric",
              })}
            </h2>
            <p className="mt-2 max-w-xl text-sm leading-6 text-white/75">
              Stay on top of meetings, delivery dates, and event milestones from
              one clear calendar.
            </p>
          </div>
            <button
            type="button"
            onClick={() => {
              onCreateEvent?.();
              setShowCreateMeeting(true);
            }}
            className="inline-flex items-center gap-2 rounded-xl bg-white px-4 py-2.5 text-sm font-semibold text-brand-700 shadow-sm transition hover:bg-brand-50"
          >
            <FiPlus /> Create event
          </button>
        </div>
        <div className="mt-7 grid gap-3 sm:grid-cols-3">
          <Summary
            label="Scheduled this month"
            value={`${calendarEvents.length} items`}
          />
          <Summary label="Today's focus" value="2 meetings" />
          <Summary label="Next deadline" value="Sep 06" />
        </div>
      </section>

      {showCreateMeeting && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4 backdrop-blur-sm">
          <div className="w-full max-w-lg rounded-xl bg-white p-6 shadow-2xl">
            <div className="flex items-center justify-between border-b pb-3">
              <h3 className="text-base font-semibold text-slate-900">Create meeting</h3>
              <button type="button" onClick={() => setShowCreateMeeting(false)} className="text-slate-400 hover:text-slate-600">x</button>
            </div>
            <form
              className="mt-4 space-y-3 text-xs"
              onSubmit={(event) => {
                event.preventDefault();
                const day = Number(newMeeting.date);
                if (!newMeeting.title.trim() || !Number.isInteger(day) || day < 1 || day > 30) return;
                setCalendarEvents((current) => [
                  ...current,
                  {
                    id: `MET-${current.length + 30}`,
                    day,
                    title: newMeeting.title.trim(),
                    time: newMeeting.time,
                    type: newMeeting.type,
                    department: newMeeting.department,
                    attendees: newMeeting.attendees,
                    location: newMeeting.location,
                    color: 'bg-brand-500'
                  }
                ]);
                setSelectedDay(day);
                setShowCreateMeeting(false);
                setNewMeeting({ ...newMeeting, title: '' });
              }}
            >
              <label className="block font-medium text-slate-700">Meeting title
                <input required value={newMeeting.title} onChange={(event) => setNewMeeting({ ...newMeeting, title: event.target.value })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500" />
              </label>
              <div className="grid grid-cols-2 gap-3">
                <label className="font-medium text-slate-700">Day
                  <input required type="number" min="1" max="30" value={newMeeting.date} onChange={(event) => setNewMeeting({ ...newMeeting, date: event.target.value })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500" />
                </label>
                <label className="font-medium text-slate-700">Time
                  <input required value={newMeeting.time} onChange={(event) => setNewMeeting({ ...newMeeting, time: event.target.value })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500" />
                </label>
              </div>
              <div className="grid grid-cols-2 gap-3">
                <label className="font-medium text-slate-700">Department
                  <select value={newMeeting.department} onChange={(event) => setNewMeeting({ ...newMeeting, department: event.target.value as DepartmentId })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500">
                    <option value="marketing">Marketing</option><option value="it">IT</option><option value="events">Event Planning</option>
                  </select>
                </label>
                <label className="font-medium text-slate-700">Type
                  <select required value={newMeeting.type} onChange={(event) => setNewMeeting({ ...newMeeting, type: event.target.value as CalendarEntryType })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500">
                    {calendarEntryTypes.map((entryType) => <option key={entryType} value={entryType}>{entryType}</option>)}
                  </select>
                </label>
              </div>
              <div className="grid grid-cols-2 gap-3">
                <label className="font-medium text-slate-700">Attendees
                  <input required value={newMeeting.attendees} onChange={(event) => setNewMeeting({ ...newMeeting, attendees: event.target.value })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500" />
                </label>
                <label className="font-medium text-slate-700">Location
                  <input required value={newMeeting.location} onChange={(event) => setNewMeeting({ ...newMeeting, location: event.target.value })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500" />
                </label>
              </div>
              <div className="flex justify-end gap-2 pt-2">
                <button type="button" onClick={() => setShowCreateMeeting(false)} className="rounded border px-4 py-2 font-medium text-slate-600 hover:bg-slate-50">Cancel</button>
                <button type="submit" className="rounded bg-brand-700 px-4 py-2 font-semibold text-white hover:bg-brand-600">Create meeting</button>
              </div>
            </form>
          </div>
        </div>
      )}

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
                <IconButton
                  label="Previous month"
                  onClick={() => {
                    setMonthOffset((current) => current - 1);
                    setSelectedDay(1);
                  }}
                >
                  <FiChevronLeft />
                </IconButton>
                <IconButton
                  label="Next month"
                  onClick={() => {
                    setMonthOffset((current) => current + 1);
                    setSelectedDay(1);
                  }}
                >
                  <FiChevronRight />
                </IconButton>
                <button
                  type="button"
                  onClick={() => {
                    setMonthOffset(0);
                    setSelectedDay(6);
                  }}
                  className="ml-1 rounded-lg bg-slate-100 px-3 py-2 text-xs font-semibold text-slate-700 transition hover:bg-slate-200"
                >
                  Today
                </button>
              </div>
              <div className="flex items-center gap-2 text-xs text-slate-500">
                <FiFilter className="text-brand-600" /> Filter by team
              </div>
            </div>
            <div className="flex flex-wrap gap-2">
              {(["all", "marketing", "it", "events"] as const).map(
                (department) => (
                  <button
                    type="button"
                    key={department}
                    onClick={() => setActiveDepartment(department)}
                    className={`rounded-full px-3 py-1.5 text-xs font-semibold transition ${activeDepartment === department ? "bg-brand-700 text-white shadow-sm" : "bg-slate-100 text-slate-600 hover:bg-brand-50 hover:text-brand-700"}`}
                  >
                    {department === "all"
                      ? "All teams"
                      : departmentNames[department]}
                  </button>
                ),
              )}
            </div>
            <div className="overflow-x-auto">
              <div className="min-w-[630px] overflow-hidden rounded-xl border border-slate-200">
                <div className="grid grid-cols-7 bg-slate-50">
                  {weekDays.map((day) => (
                    <div
                      key={day}
                      className="border-b border-r border-slate-200 px-2 py-3 text-center text-[10px] font-bold uppercase tracking-wider text-slate-400 last:border-r-0"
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
                      events={monthEvents}
                      onSelect={setSelectedDay}
                    />
                  ))}
                </div>
              </div>
            </div>
            <div className="flex flex-wrap gap-x-5 gap-y-2 text-xs text-slate-500">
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
          <div className="divide-y divide-slate-100">
            {selectedEvents.length ? (
              selectedEvents.map((event) => (
                <article
                  key={event.id}
                  className="p-5 transition hover:bg-slate-50"
                >
                  <div className="flex gap-3">
                    <PageIcon page={event.department} className="mt-1 text-lg" />
                    <div className="min-w-0">
                      <p className="font-semibold text-slate-800">
                        {event.title}
                      </p>
                      <p className="mt-1 text-xs text-slate-500">
                        {event.type}
                      </p>
                    </div>
                  </div>
                  <dl className="mt-5 space-y-3 pl-6 text-xs text-slate-600">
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
                <FiCalendar className="mx-auto text-2xl text-slate-300" />
                <p className="mt-3 text-sm font-medium text-slate-600">
                  Nothing planned
                </p>
                <p className="mt-1 text-xs text-slate-400">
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
    <div className="rounded-xl bg-white/10 p-3 backdrop-blur">
      <p className="text-xs text-white/65">{label}</p>
      <p className="mt-1 text-xl font-semibold">{value}</p>
    </div>
  );
}
function IconButton({
  children,
  label,
  onClick,
}: {
  children: ReactNode;
  label: string;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      aria-label={label}
      onClick={onClick}
      className="grid h-9 w-9 place-items-center rounded-lg border border-slate-200 text-slate-600 transition hover:border-brand-300 hover:bg-brand-50 hover:text-brand-700"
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
      <span className="text-slate-400">{icon}</span>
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
      className={`min-h-24 border-b border-r border-slate-200 p-2.5 text-left transition last:border-r-0 ${!valid ? "bg-slate-50/60" : "hover:bg-brand-50/60"} ${selected ? "bg-brand-50 ring-2 ring-inset ring-brand-500" : ""}`}
    >
      <span
        className={`grid h-7 w-7 place-items-center rounded-full text-xs font-semibold ${selected ? "bg-brand-700 text-white" : "text-slate-600"}`}
      >
        {valid ? day : ""}
      </span>
      {dayEvents.length > 0 && (
        <div className="mt-3 space-y-1.5">
          {dayEvents.slice(0, 2).map((event) => (
            <span
              key={event.id}
              className="flex items-center gap-1.5 truncate text-[10px] font-medium text-slate-600"
            >
              <PageIcon page={event.department} className="text-sm" />
              {event.title}
            </span>
          ))}
          {dayEvents.length > 2 && (
            <span className="text-[10px] font-semibold text-brand-700">
              +{dayEvents.length - 2} more
            </span>
          )}
        </div>
      )}
    </button>
  );
}
