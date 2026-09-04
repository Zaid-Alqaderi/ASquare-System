"use client";

import { useState } from "react";
import { DepartmentDot, Panel } from "@/shared/components/ui";

interface CalendarEvent {
  id: string;
  day: number;
  title: string;
  time: string;
  type: string;
  department: "marketing" | "it" | "events";
  attendees: string;
  location: string;
  color: string;
}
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
    color: "bg-red-500",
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
    color: "bg-red-500",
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

export function CalendarPage() {
  const [selectedDay, setSelectedDay] = useState(6);
  const selected = events.filter((event) => event.day === selectedDay);
  const firstDayOffset = 2; // September 2026 starts on Tuesday
  const cells = Array.from(
    { length: 35 },
    (_, index) => index - firstDayOffset + 1,
  );
  return (
    <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_350px]">
      <Panel
        title="September 2026"
        sub="Select a date to see meetings, deadlines and event details."
      >
        <div className="p-5">
          <div className="mb-5 flex flex-wrap gap-4 text-xs text-slate-500">
            <span className="flex items-center gap-1.5">
              <i className="h-2.5 w-2.5 rounded-full bg-red-500" />
              Meetings
            </span>
            <span className="flex items-center gap-1.5">
              <i className="h-2.5 w-2.5 rounded-full bg-brand-500" />
              Tasks
            </span>
            <span className="flex items-center gap-1.5">
              <i className="h-2.5 w-2.5 rounded-full bg-orange-500" />
              Events
            </span>
            <span className="ml-auto">Click a date for details</span>
          </div>
          <div className="grid grid-cols-7 border-l border-t border-slate-200">
            {["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"].map((day) => (
              <div
                key={day}
                className="border-b border-r border-slate-200 bg-slate-50 px-2 py-2 text-center text-[10px] font-semibold uppercase tracking-wider text-slate-400"
              >
                {day}
              </div>
            ))}
            {cells.map((day, index) => {
              const dayEvents = events.filter((event) => event.day === day);
              const valid = day > 0 && day <= 30;
              return (
                <button
                  type="button"
                  key={index}
                  disabled={!valid}
                  onClick={() => setSelectedDay(day)}
                  className={
                    "min-h-20 border-b border-r border-slate-200 p-2 text-left transition sm:min-h-24 " +
                    (!valid ? "bg-slate-50/50" : "hover:bg-brand-50") +
                    (selectedDay === day
                      ? " bg-brand-50 ring-2 ring-inset ring-brand-400"
                      : "")
                  }
                >
                  <span
                    className={
                      "grid h-6 w-6 place-items-center rounded-full text-xs font-medium " +
                      (selectedDay === day
                        ? "bg-brand-700 text-white"
                        : "text-slate-600")
                    }
                  >
                    {valid ? day : ""}
                  </span>
                  {dayEvents.length > 0 && (
                    <span className="mt-3 flex gap-1">
                      {dayEvents.slice(0, 3).map((event) => (
                        <i
                          key={event.id}
                          className={"h-2 w-2 rounded-full " + event.color}
                          title={event.title}
                        />
                      ))}
                    </span>
                  )}
                </button>
              );
            })}
          </div>
        </div>
      </Panel>
      <Panel
        title={selectedDay + " September"}
        sub={selected.length ? "Scheduled items" : "No scheduled items"}
      >
        <div className="divide-y divide-slate-100">
          {selected.length ? (
            selected.map((event) => (
              <article key={event.id} className="p-5">
                <div className="flex items-start gap-3">
                  <i
                    className={
                      "mt-1 h-3 w-3 shrink-0 rounded-full " + event.color
                    }
                  />
                  <div>
                    <p className="font-semibold">{event.title}</p>
                    <p className="mt-1 text-xs text-slate-500">
                      {event.time} · {event.type}
                    </p>
                  </div>
                </div>
                <dl className="mt-4 space-y-2 pl-6 text-xs text-slate-500">
                  <div>
                    <dt className="inline text-slate-400">For: </dt>
                    <dd className="inline">{event.attendees}</dd>
                  </div>
                  <div>
                    <dt className="inline text-slate-400">Where: </dt>
                    <dd className="inline">{event.location}</dd>
                  </div>
                  <div className="flex items-center">
                    <DepartmentDot id={event.department} />
                    {event.department === "it"
                      ? "IT"
                      : event.department === "events"
                        ? "Event Planning"
                        : "Marketing"}
                  </div>
                </dl>
              </article>
            ))
          ) : (
            <div className="p-8 text-center text-sm text-slate-500">
              Nothing is planned for this date.
            </div>
          )}
        </div>
      </Panel>
    </div>
  );
}
