import type {
  CalendarEntryDetail,
  CalendarEntryListItem,
  CalendarEntryType,
  CalendarListFilter,
  CalendarLocationType,
  CalendarStatus,
} from "@/shared/lib/api";
import {
  formatDateOnly,
  formatInstant,
} from "@/shared/components/data-panels/format";

type Tone = "slate" | "teal" | "amber" | "red" | "violet" | "green";

export const ENTRY_TYPE_LABEL: Record<CalendarEntryType, string> = {
  DepartmentMeeting: "Department meeting",
  EventDate: "Event",
  Project: "Project",
  ClientMeeting: "Client meeting",
  OnSiteMeeting: "On-site meeting",
};

export const ENTRY_TYPE_DOT: Record<CalendarEntryType, string> = {
  DepartmentMeeting: "bg-rose-500",
  EventDate: "bg-orange-500",
  Project: "bg-asquare-primary",
  ClientMeeting: "bg-violet-500",
  OnSiteMeeting: "bg-emerald-500",
};

export const FILTER_LABEL: Record<CalendarListFilter, string> = {
  All: "All",
  DepartmentMeetings: "Department meetings",
  Events: "Events",
  Projects: "Projects",
  ClientMeetings: "Client meetings",
  OnSiteMeetings: "On-site meetings",
};

export const STATUS_TONE: Record<CalendarStatus, Tone> = {
  Scheduled: "teal",
  Cancelled: "red",
  Archived: "slate",
};

export const LOCATION_LABEL: Record<CalendarLocationType, string> = {
  Physical: "In person",
  Online: "Online",
  Hybrid: "Hybrid",
  Unspecified: "Not specified",
};

/** Project entries are all-day date ranges with no participants; everything else is a meeting-like entry. */
export const isProject = (entry: { entryType: CalendarEntryType }) =>
  entry.entryType === "Project";

/** MeetingDetailsAuthorization.EligibleEntryTypes: only these parents accept meeting details (EventDate and Project get 409). */
export const hasMeetingDetails = (entry: { entryType: CalendarEntryType }) =>
  entry.entryType === "DepartmentMeeting" ||
  entry.entryType === "ClientMeeting" ||
  entry.entryType === "OnSiteMeeting";

export const pad = (value: number) => String(value).padStart(2, "0");

export const dayKey = (date: Date) =>
  `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;

export function parseDayKey(key: string): Date {
  const [year, month, day] = key.split("-").map(Number);
  return new Date(year, month - 1, day);
}

/** yyyy-MM-dd of an instant as seen in `timeZone` (the entry's own zone, so a 23:30 meeting stays on its day). */
export function instantDayKey(
  instant: string,
  timeZone: string | null,
): string {
  const date = new Date(instant);
  try {
    return new Intl.DateTimeFormat("en-CA", {
      ...(timeZone ? { timeZone } : {}),
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
    }).format(date);
  } catch {
    return dayKey(date);
  }
}

/** Every day (yyyy-MM-dd) the entry touches, capped so a bad range cannot flood the grid. */
export function entryDayKeys(entry: CalendarEntryListItem): string[] {
  let start: string | null;
  let end: string | null;
  if (entry.isAllDay || isProject(entry)) {
    start = entry.startDate;
    end = entry.endDate ?? entry.startDate;
  } else if (entry.startsAt) {
    start = instantDayKey(entry.startsAt, entry.timeZoneId);
    end = entry.endsAt ? instantDayKey(entry.endsAt, entry.timeZoneId) : start;
  } else {
    return [];
  }
  if (!start || !end) return [];

  const keys: string[] = [];
  const cursor = parseDayKey(start);
  const last = parseDayKey(end);
  for (let guard = 0; cursor <= last && guard < 92; guard += 1) {
    keys.push(dayKey(cursor));
    cursor.setDate(cursor.getDate() + 1);
  }
  return keys;
}

export function formatWhen(entry: CalendarEntryListItem): string {
  if (entry.isAllDay || isProject(entry)) {
    if (!entry.startDate) return "-";
    return entry.endDate && entry.endDate !== entry.startDate
      ? `${formatDateOnly(entry.startDate)} - ${formatDateOnly(entry.endDate)}`
      : formatDateOnly(entry.startDate);
  }
  const zone = entry.timeZoneId ? ` (${entry.timeZoneId})` : "";
  return `${formatInstant(entry.startsAt, entry.timeZoneId)} - ${formatTimeOnly(entry.endsAt, entry.timeZoneId)}${zone}`;
}

export function formatTimeOnly(
  value: string | null,
  timeZone: string | null,
): string {
  if (!value) return "-";
  const date = new Date(value);
  try {
    return date.toLocaleTimeString("en-US", {
      hour: "numeric",
      minute: "2-digit",
      ...(timeZone ? { timeZone } : {}),
    });
  } catch {
    return date.toLocaleTimeString("en-US", {
      hour: "numeric",
      minute: "2-digit",
    });
  }
}

export function formatWhere(entry: CalendarEntryDetail): string {
  const parts: string[] = [];
  if (entry.locationText) parts.push(entry.locationText);
  if (entry.onlineMeetingUrl) parts.push(entry.onlineMeetingUrl);
  return parts.length ? parts.join(" / ") : LOCATION_LABEL[entry.locationType];
}

/** Which lifecycle actions the backend allows from the entry's current status (DatabaseCalendarCommandService). */
export const canEditEntry = (entry: CalendarEntryDetail) =>
  entry.status === "Scheduled";
export const canCancelEntry = (entry: CalendarEntryDetail) =>
  entry.status === "Scheduled";
export const canArchiveEntry = (entry: CalendarEntryDetail) =>
  entry.status === "Scheduled" || entry.status === "Cancelled";
export const canRestoreEntry = (entry: CalendarEntryDetail) =>
  entry.status === "Archived";
export const canEditParticipants = (entry: CalendarEntryDetail) =>
  entry.status === "Scheduled" && !isProject(entry);

/** Whether the entry's end has already passed (for all-day/project entries, "today" doesn't count as ended yet). */
export function hasEntryEnded(
  entry: CalendarEntryListItem,
  now: Date = new Date(),
): boolean {
  if (entry.isAllDay || isProject(entry)) {
    const end = entry.endDate ?? entry.startDate;
    return end ? end < dayKey(now) : false;
  }

  return entry.endsAt ? new Date(entry.endsAt) < now : false;
}
