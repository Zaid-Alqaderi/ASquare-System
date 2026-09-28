// Mirrors A.Square.InternalSystem.Calendar (CalendarContracts.cs). There is no separate Projects resource: a project is
// a calendar entry with entryType "Project".

export const CALENDAR_ENTRY_TYPES = [
  "DepartmentMeeting",
  "EventDate",
  "Project",
  "ClientMeeting",
  "OnSiteMeeting",
] as const;
export type CalendarEntryType = (typeof CALENDAR_ENTRY_TYPES)[number];

export const CALENDAR_STATUSES = [
  "Scheduled",
  "Cancelled",
  "Archived",
] as const;
export type CalendarStatus = (typeof CALENDAR_STATUSES)[number];

export const CALENDAR_LOCATION_TYPES = [
  "Physical",
  "Online",
  "Hybrid",
  "Unspecified",
] as const;
export type CalendarLocationType = (typeof CALENDAR_LOCATION_TYPES)[number];

export const CALENDAR_PARTICIPANT_ROLES = ["Organizer", "Attendee"] as const;
export type CalendarParticipantRole =
  (typeof CALENDAR_PARTICIPANT_ROLES)[number];

export const CALENDAR_PROJECT_SCOPES = ["Department", "CompanyWide"] as const;
export type CalendarProjectScope = (typeof CALENDAR_PROJECT_SCOPES)[number];

export const CALENDAR_LIST_FILTERS = [
  "All",
  "DepartmentMeetings",
  "Events",
  "Projects",
  "ClientMeetings",
  "OnSiteMeetings",
] as const;
export type CalendarListFilter = (typeof CALENDAR_LIST_FILTERS)[number];

export const CALENDAR_STATUS_FILTERS = [
  "Scheduled",
  "Cancelled",
  "Archived",
  "Any",
] as const;
export type CalendarStatusFilter = (typeof CALENDAR_STATUS_FILTERS)[number];

export type CalendarTimePhase = "Upcoming" | "Past";

export interface CalendarDepartmentRef {
  id: string;
  name: string;
}

export interface CalendarEmployeeRef {
  employeeId: string;
  displayName: string;
}

export interface CalendarInternalParticipant {
  participantId: string;
  employeeId: string;
  displayName: string;
  participantRole: CalendarParticipantRole;
}

export interface CalendarExternalParticipant {
  externalParticipantId: string;
  displayName: string;
  organizationName: string | null;
  email: string | null;
}

/** All-day / project entries carry startDate+endDate (yyyy-MM-dd); timed entries carry startsAt+endsAt+timeZoneId. */
export interface CalendarEntryListItem {
  id: string;
  entryType: CalendarEntryType;
  title: string;
  projectScope: CalendarProjectScope | null;
  department: CalendarDepartmentRef | null;
  clientNameSnapshot: string | null;
  isAllDay: boolean;
  startDate: string | null;
  endDate: string | null;
  startsAt: string | null;
  endsAt: string | null;
  timeZoneId: string | null;
  locationType: CalendarLocationType;
  status: CalendarStatus;
}

export interface CalendarEntryDetail extends CalendarEntryListItem {
  description: string | null;
  locationText: string | null;
  onlineMeetingUrl: string | null;
  rowVersion: string;
  createdAt: string;
  updatedAt: string;
  createdBy: CalendarEmployeeRef;
  cancelledBy: CalendarEmployeeRef | null;
  cancelledAt: string | null;
  archivedBy: CalendarEmployeeRef | null;
  archivedAt: string | null;
  internalParticipants: CalendarInternalParticipant[];
  externalParticipants: CalendarExternalParticipant[];
}

export interface CalendarListResult {
  items: CalendarEntryListItem[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CalendarListQuery {
  filter?: CalendarListFilter;
  status?: CalendarStatusFilter;
  timePhase?: CalendarTimePhase | null;
  /** yyyy-MM-dd */
  from?: string | null;
  /** yyyy-MM-dd */
  to?: string | null;
  departmentId?: string | null;
  page?: number;
  pageSize?: number;
  search?: string | null;
}

export interface CalendarInternalParticipantInput {
  employeeId: string;
  participantRole: CalendarParticipantRole;
}

export interface CalendarExternalParticipantInput {
  displayName: string;
  organizationName?: string | null;
  email?: string | null;
}

/** `externalParticipantId` keeps an existing external participant (PUT is a full replace of the list). */
export interface CalendarExternalParticipantPutInput extends CalendarExternalParticipantInput {
  externalParticipantId?: string | null;
}

/** Where the entry happens. The backend requires exactly the fields that match `locationType`. */
export type CalendarLocationInput =
  | { locationType: "Physical"; locationText: string }
  | { locationType: "Online"; onlineMeetingUrl: string }
  | { locationType: "Hybrid"; locationText: string; onlineMeetingUrl: string }
  | { locationType: "Unspecified" };

/** When the entry happens. All-day uses dates, timed uses RFC 3339 instants (`Z` or numeric offset) plus an IANA zone. */
export type CalendarWhenInput =
  | { isAllDay: true; startDate: string; endDate: string }
  | {
      isAllDay: false;
      startsAt: string;
      endsAt: string;
      timeZoneId: string;
    };

interface CalendarMeetingCreateBase {
  title: string;
  description?: string | null;
  when: CalendarWhenInput;
  location: CalendarLocationInput;
  internalParticipants?: CalendarInternalParticipantInput[];
}

/**
 * One create shape per entryType, matching the backend's per-type allowlist (CalendarJsonPropertyAllowlists).
 * `buildCalendarCreateBody` turns it into exactly the properties the backend accepts for that type.
 */
export type CalendarCreateInput =
  | (CalendarMeetingCreateBase & {
      entryType: "DepartmentMeeting";
      departmentId: string;
    })
  | (CalendarMeetingCreateBase & { entryType: "EventDate" })
  | (CalendarMeetingCreateBase & { entryType: "OnSiteMeeting" })
  | (CalendarMeetingCreateBase & {
      entryType: "ClientMeeting";
      clientNameSnapshot: string;
      externalParticipants?: CalendarExternalParticipantInput[];
    })
  | {
      entryType: "Project";
      title: string;
      description?: string | null;
      /** Project entries are always all-day and always locationType "Unspecified". */
      startDate: string;
      endDate: string;
      projectScope: "Department";
      departmentId: string;
    }
  | {
      entryType: "Project";
      title: string;
      description?: string | null;
      startDate: string;
      endDate: string;
      projectScope: "CompanyWide";
    };

/**
 * PATCH body. `rowVersion` is required. Project entries only accept title, description, startDate, endDate; other
 * types also accept clientNameSnapshot (ClientMeeting only) and the time/location fields.
 */
export interface CalendarPatchInput {
  rowVersion: string;
  title?: string;
  description?: string | null;
  clientNameSnapshot?: string;
  isAllDay?: boolean;
  startDate?: string;
  endDate?: string;
  startsAt?: string;
  endsAt?: string;
  timeZoneId?: string | null;
  locationType?: CalendarLocationType;
  locationText?: string | null;
  onlineMeetingUrl?: string | null;
}

export interface CalendarLifecycleInput {
  rowVersion: string;
}

export interface CalendarParticipantsPutInput {
  rowVersion: string;
  internalParticipants: CalendarInternalParticipantInput[];
  externalParticipants: CalendarExternalParticipantPutInput[];
}

// ---- MeetingDetails: /api/v1/calendar/{calendarEntryId}/details ----

export interface MeetingDiscussionPoint {
  id: string;
  content: string;
  displayOrder: number;
}

export interface MeetingDecision {
  id: string;
  content: string;
  displayOrder: number;
}

export interface MeetingActionItem {
  id: string;
  description: string;
  ownerEmployeeId: string | null;
  /** yyyy-MM-dd */
  dueDate: string | null;
  displayOrder: number;
}

export interface MeetingDetailsParent {
  title: string;
  entryType: CalendarEntryType;
  status: CalendarStatus;
  isAllDay: boolean;
  startDate: string | null;
  endDate: string | null;
  startsAt: string | null;
  endsAt: string | null;
  timeZoneId: string | null;
}

export interface MeetingDetails {
  calendarEntryId: string;
  id: string;
  summary: string | null;
  additionalNotes: string | null;
  discussionPoints: MeetingDiscussionPoint[];
  decisions: MeetingDecision[];
  actionItems: MeetingActionItem[];
  recordedByEmployeeId: string;
  createdAt: string;
  updatedAt: string;
  rowVersion: string;
  parent: MeetingDetailsParent;
}

export interface MeetingActionItemInput {
  description: string;
  ownerEmployeeId?: string | null;
  dueDate?: string | null;
}

/** Order in the array becomes `displayOrder`; the backend assigns it. */
export interface MeetingDetailsContentInput {
  summary?: string | null;
  additionalNotes?: string | null;
  discussionPoints?: { content: string }[];
  decisions?: { content: string }[];
  actionItems?: MeetingActionItemInput[];
}

export type MeetingDetailsCreateInput = MeetingDetailsContentInput;

/** Collections use replace semantics: send the whole collection to change it, omit it to leave it alone. */
export interface MeetingDetailsPatchInput extends MeetingDetailsContentInput {
  rowVersion: string;
}
