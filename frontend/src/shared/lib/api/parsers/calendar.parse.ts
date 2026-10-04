import { InternalApiIntegrityError } from "../errors/api.errors";
import {
  requireArray,
  requireBoolean,
  requireGuid,
  requireNullableGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import {
  CALENDAR_ENTRY_TYPES,
  CALENDAR_LOCATION_TYPES,
  CALENDAR_PARTICIPANT_ROLES,
  CALENDAR_PROJECT_SCOPES,
  CALENDAR_STATUSES,
} from "../types/calendar.types";
import type {
  CalendarDepartmentRef,
  CalendarEmployeeRef,
  CalendarEntryDetail,
  CalendarEntryListItem,
  CalendarExternalParticipant,
  CalendarInternalParticipant,
  CalendarListResult,
  MeetingActionItem,
  MeetingDecision,
  MeetingDetails,
  MeetingDetailsParent,
  MeetingDiscussionPoint,
  MeetingNote,
} from "../types/calendar.types";
import { parseNullable, requireObject, requireOneOf } from "./parse.helpers";

function parseDepartmentRef(value: unknown): CalendarDepartmentRef {
  const record = requireObject(value, "Calendar department");
  return {
    id: requireGuid(record.id, "department.id"),
    name: requireString(record.name, "department.name"),
  };
}

function parseEmployeeRef(value: unknown): CalendarEmployeeRef {
  const record = requireObject(value, "Calendar employee reference");
  return {
    employeeId: requireGuid(record.employeeId, "employeeId"),
    displayName: requireString(record.displayName, "displayName"),
  };
}

function parseInternalParticipant(value: unknown): CalendarInternalParticipant {
  const record = requireObject(value, "Calendar participant");
  return {
    participantId: requireGuid(record.participantId, "participantId"),
    employeeId: requireGuid(record.employeeId, "employeeId"),
    displayName: requireString(record.displayName, "displayName"),
    participantRole: requireOneOf(
      record.participantRole,
      CALENDAR_PARTICIPANT_ROLES,
      "participantRole",
    ),
  };
}

function parseExternalParticipant(value: unknown): CalendarExternalParticipant {
  const record = requireObject(value, "Calendar external participant");
  return {
    externalParticipantId: requireGuid(
      record.externalParticipantId,
      "externalParticipantId",
    ),
    displayName: requireString(record.displayName, "displayName"),
    organizationName: requireNullableString(
      record.organizationName,
      "organizationName",
    ),
    email: requireNullableString(record.email, "email"),
  };
}

function parseListItemFields(
  record: Record<string, unknown>,
): CalendarEntryListItem {
  return {
    id: requireGuid(record.id, "id"),
    entryType: requireOneOf(
      record.entryType,
      CALENDAR_ENTRY_TYPES,
      "entryType",
    ),
    title: requireString(record.title, "title"),
    projectScope:
      record.projectScope === null || record.projectScope === undefined
        ? null
        : requireOneOf(
            record.projectScope,
            CALENDAR_PROJECT_SCOPES,
            "projectScope",
          ),
    department: parseNullable(record.department, parseDepartmentRef),
    clientNameSnapshot: requireNullableString(
      record.clientNameSnapshot,
      "clientNameSnapshot",
    ),
    isAllDay: requireBoolean(record.isAllDay, "isAllDay"),
    startDate: requireNullableString(record.startDate, "startDate"),
    endDate: requireNullableString(record.endDate, "endDate"),
    startsAt: requireNullableString(record.startsAt, "startsAt"),
    endsAt: requireNullableString(record.endsAt, "endsAt"),
    timeZoneId: requireNullableString(record.timeZoneId, "timeZoneId"),
    locationType: requireOneOf(
      record.locationType,
      CALENDAR_LOCATION_TYPES,
      "locationType",
    ),
    status: requireOneOf(record.status, CALENDAR_STATUSES, "status"),
  };
}

export function parseCalendarEntryListItem(
  value: unknown,
): CalendarEntryListItem {
  return parseListItemFields(requireObject(value, "Calendar list item"));
}

export function parseCalendarListResult(payload: unknown): CalendarListResult {
  const record = requireObject(payload, "Calendar list payload");
  return {
    items: requireArray(record.items, "items").map(parseCalendarEntryListItem),
    page: requireNumber(record.page, "page"),
    pageSize: requireNumber(record.pageSize, "pageSize"),
    totalCount: requireNumber(record.totalCount, "totalCount"),
  };
}

export function parseCalendarEntryDetail(
  payload: unknown,
): CalendarEntryDetail {
  const record = requireObject(payload, "Calendar entry payload");
  return {
    ...parseListItemFields(record),
    description: requireNullableString(record.description, "description"),
    locationText: requireNullableString(record.locationText, "locationText"),
    onlineMeetingUrl: requireNullableString(
      record.onlineMeetingUrl,
      "onlineMeetingUrl",
    ),
    rowVersion: requireGuid(record.rowVersion, "rowVersion"),
    createdAt: requireString(record.createdAt, "createdAt"),
    updatedAt: requireString(record.updatedAt, "updatedAt"),
    createdBy: parseEmployeeRef(record.createdBy),
    cancelledBy: parseNullable(record.cancelledBy, parseEmployeeRef),
    cancelledAt: requireNullableString(record.cancelledAt, "cancelledAt"),
    archivedBy: parseNullable(record.archivedBy, parseEmployeeRef),
    archivedAt: requireNullableString(record.archivedAt, "archivedAt"),
    internalParticipants: requireArray(
      record.internalParticipants,
      "internalParticipants",
    ).map(parseInternalParticipant),
    externalParticipants: requireArray(
      record.externalParticipants,
      "externalParticipants",
    ).map(parseExternalParticipant),
  };
}

// ---- MeetingDetails ----

function parseNote(value: unknown): MeetingNote {
  const record = requireObject(value, "Note");
  return {
    id: requireGuid(record.id, "notes.id"),
    content: requireString(record.content, "notes.content"),
    authorEmployeeId: requireGuid(
      record.authorEmployeeId,
      "notes.authorEmployeeId",
    ),
    createdAt: requireString(record.createdAt, "notes.createdAt"),
  };
}

function parseDiscussionPoint(value: unknown): MeetingDiscussionPoint {
  const record = requireObject(value, "Discussion point");
  return {
    id: requireGuid(record.id, "discussionPoints.id"),
    content: requireString(record.content, "discussionPoints.content"),
    authorEmployeeId: requireGuid(
      record.authorEmployeeId,
      "discussionPoints.authorEmployeeId",
    ),
    createdAt: requireString(record.createdAt, "discussionPoints.createdAt"),
  };
}

function parseDecision(value: unknown): MeetingDecision {
  const record = requireObject(value, "Decision");
  return {
    id: requireGuid(record.id, "decisions.id"),
    content: requireString(record.content, "decisions.content"),
    authorEmployeeId: requireGuid(
      record.authorEmployeeId,
      "decisions.authorEmployeeId",
    ),
    createdAt: requireString(record.createdAt, "decisions.createdAt"),
  };
}

function parseActionItem(value: unknown): MeetingActionItem {
  const record = requireObject(value, "Action item");
  return {
    id: requireGuid(record.id, "actionItems.id"),
    description: requireString(record.description, "actionItems.description"),
    ownerEmployeeId: requireNullableGuid(
      record.ownerEmployeeId,
      "actionItems.ownerEmployeeId",
    ),
    dueDate: requireNullableString(record.dueDate, "actionItems.dueDate"),
    authorEmployeeId: requireGuid(
      record.authorEmployeeId,
      "actionItems.authorEmployeeId",
    ),
    createdAt: requireString(record.createdAt, "actionItems.createdAt"),
  };
}

function parseMeetingParent(value: unknown): MeetingDetailsParent {
  const record = requireObject(value, "Meeting details parent");
  return {
    title: requireString(record.title, "parent.title"),
    entryType: requireOneOf(
      record.entryType,
      CALENDAR_ENTRY_TYPES,
      "parent.entryType",
    ),
    status: requireOneOf(record.status, CALENDAR_STATUSES, "parent.status"),
    isAllDay: requireBoolean(record.isAllDay, "parent.isAllDay"),
    startDate: requireNullableString(record.startDate, "parent.startDate"),
    endDate: requireNullableString(record.endDate, "parent.endDate"),
    startsAt: requireNullableString(record.startsAt, "parent.startsAt"),
    endsAt: requireNullableString(record.endsAt, "parent.endsAt"),
    timeZoneId: requireNullableString(record.timeZoneId, "parent.timeZoneId"),
  };
}

export function parseMeetingDetails(payload: unknown): MeetingDetails {
  const record = requireObject(payload, "Meeting details payload");

  if (!record.parent) {
    throw new InternalApiIntegrityError("Missing object field 'parent'.");
  }

  return {
    calendarEntryId: requireGuid(record.calendarEntryId, "calendarEntryId"),
    id: requireGuid(record.id, "id"),
    notes: requireArray(record.notes, "notes").map(parseNote),
    discussionPoints: requireArray(
      record.discussionPoints,
      "discussionPoints",
    ).map(parseDiscussionPoint),
    decisions: requireArray(record.decisions, "decisions").map(parseDecision),
    actionItems: requireArray(record.actionItems, "actionItems").map(
      parseActionItem,
    ),
    createdAt: requireString(record.createdAt, "createdAt"),
    updatedAt: requireString(record.updatedAt, "updatedAt"),
    parent: parseMeetingParent(record.parent),
  };
}
