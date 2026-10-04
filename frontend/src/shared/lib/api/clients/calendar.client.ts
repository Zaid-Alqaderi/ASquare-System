import { API_PATHS } from "../api.config";
import {
  requestInternalJson,
  requestInternalJsonOrNotFound,
} from "../client/api.client";
import {
  parseCalendarEntryDetail,
  parseCalendarListResult,
  parseMeetingDetails,
} from "../parsers/calendar.parse";
import type {
  CalendarCreateInput,
  CalendarLifecycleInput,
  CalendarListQuery,
  CalendarParticipantsPutInput,
  CalendarPatchInput,
  MeetingActionItemAddInput,
} from "../types/calendar.types";

const trimmed = (value: string | null | undefined) => value?.trim() ?? "";

function buildCalendarListPath(query: CalendarListQuery = {}) {
  const params = new URLSearchParams();
  if (query.filter) params.set("filter", query.filter);
  if (query.status) params.set("status", query.status);
  if (query.timePhase) params.set("timePhase", query.timePhase);
  if (query.from) params.set("from", query.from);
  if (query.to) params.set("to", query.to);
  if (query.departmentId) params.set("departmentId", query.departmentId);
  if (query.page != null) params.set("page", String(query.page));
  if (query.pageSize != null) params.set("pageSize", String(query.pageSize));
  if (query.search?.trim()) params.set("search", query.search.trim());

  const qs = params.toString();
  return qs ? `${API_PATHS.calendar.list}?${qs}` : API_PATHS.calendar.list;
}

/**
 * The backend validates POST bodies per entryType against an allowlist and rejects any property outside it, even
 * null (`CalendarJsonPropertyAllowlists`). This emits exactly the properties allowed for the type:
 *  - all types:          entryType, title, description?, isAllDay, locationType
 *  - DepartmentMeeting:  + departmentId, internalParticipants?, time, location
 *  - EventDate:          + internalParticipants?, time, location
 *  - OnSiteMeeting:      + internalParticipants?, time, location
 *  - ClientMeeting:      + clientNameSnapshot, internalParticipants?, externalParticipants?, time, location
 *  - Project:            + projectScope, departmentId (Department scope only), startDate, endDate.
 *                        Always isAllDay=true and locationType=Unspecified (locationText/onlineMeetingUrl forbidden).
 */
export function buildCalendarCreateBody(
  input: CalendarCreateInput,
): Record<string, unknown> {
  const description = trimmed(input.description);
  const body: Record<string, unknown> = {
    entryType: input.entryType,
    title: input.title.trim(),
  };
  if (description) {
    body.description = description;
  }

  if (input.entryType === "Project") {
    body.isAllDay = true;
    body.locationType = "Unspecified";
    body.startDate = input.startDate;
    body.endDate = input.endDate;
    body.projectScope = input.projectScope;
    if (input.projectScope === "Department") {
      body.departmentId = input.departmentId;
    }
    return body;
  }

  body.isAllDay = input.when.isAllDay;
  if (input.when.isAllDay) {
    body.startDate = input.when.startDate;
    body.endDate = input.when.endDate;
  } else {
    body.startsAt = input.when.startsAt;
    body.endsAt = input.when.endsAt;
    body.timeZoneId = input.when.timeZoneId;
  }

  body.locationType = input.location.locationType;
  if (
    input.location.locationType === "Physical" ||
    input.location.locationType === "Hybrid"
  ) {
    body.locationText = input.location.locationText.trim();
  }
  if (
    input.location.locationType === "Online" ||
    input.location.locationType === "Hybrid"
  ) {
    body.onlineMeetingUrl = input.location.onlineMeetingUrl.trim();
  }

  if (input.entryType === "DepartmentMeeting") {
    body.departmentId = input.departmentId;
  }
  if (input.entryType === "ClientMeeting") {
    body.clientNameSnapshot = input.clientNameSnapshot.trim();
  }
  if (input.internalParticipants?.length) {
    body.internalParticipants = input.internalParticipants;
  }
  if (
    input.entryType === "ClientMeeting" &&
    input.externalParticipants?.length
  ) {
    body.externalParticipants = input.externalParticipants.map(
      (participant) => ({
        displayName: participant.displayName.trim(),
        organizationName: trimmed(participant.organizationName) || null,
        email: trimmed(participant.email) || null,
      }),
    );
  }

  return body;
}

const jsonBody = (body: unknown) => JSON.stringify(body);

export const calendarApi = {
  list: async (query: CalendarListQuery = {}, signal?: AbortSignal) =>
    parseCalendarListResult(
      await requestInternalJson(buildCalendarListPath(query), { signal }),
    ),

  /** null when the entry does not exist or is not visible to the caller (404). */
  byId: async (id: string, signal?: AbortSignal) => {
    const payload = await requestInternalJsonOrNotFound(
      API_PATHS.calendar.byId(id),
      { signal },
    );
    return payload === null ? null : parseCalendarEntryDetail(payload);
  },

  create: async (input: CalendarCreateInput, signal?: AbortSignal) =>
    parseCalendarEntryDetail(
      await requestInternalJson(API_PATHS.calendar.create, {
        method: "POST",
        body: jsonBody(buildCalendarCreateBody(input)),
        signal,
      }),
    ),

  /** `input.rowVersion` is required; a stale one answers 409. */
  patch: async (id: string, input: CalendarPatchInput, signal?: AbortSignal) =>
    parseCalendarEntryDetail(
      await requestInternalJson(API_PATHS.calendar.byId(id), {
        method: "PATCH",
        body: jsonBody(input),
        signal,
      }),
    ),

  cancel: async (
    id: string,
    input: CalendarLifecycleInput,
    signal?: AbortSignal,
  ) =>
    parseCalendarEntryDetail(
      await requestInternalJson(API_PATHS.calendar.cancel(id), {
        method: "POST",
        body: jsonBody({ rowVersion: input.rowVersion }),
        signal,
      }),
    ),

  archive: async (
    id: string,
    input: CalendarLifecycleInput,
    signal?: AbortSignal,
  ) =>
    parseCalendarEntryDetail(
      await requestInternalJson(API_PATHS.calendar.archive(id), {
        method: "POST",
        body: jsonBody({ rowVersion: input.rowVersion }),
        signal,
      }),
    ),

  restore: async (
    id: string,
    input: CalendarLifecycleInput,
    signal?: AbortSignal,
  ) =>
    parseCalendarEntryDetail(
      await requestInternalJson(API_PATHS.calendar.restore(id), {
        method: "POST",
        body: jsonBody({ rowVersion: input.rowVersion }),
        signal,
      }),
    ),

  /** PUT replaces both participant lists in full. Project entries have no participants. */
  putParticipants: async (
    id: string,
    input: CalendarParticipantsPutInput,
    signal?: AbortSignal,
  ) =>
    parseCalendarEntryDetail(
      await requestInternalJson(API_PATHS.calendar.participants(id), {
        method: "PUT",
        body: jsonBody({
          rowVersion: input.rowVersion,
          internalParticipants: input.internalParticipants,
          externalParticipants: input.externalParticipants.map(
            (participant) => ({
              ...(participant.externalParticipantId
                ? { externalParticipantId: participant.externalParticipantId }
                : {}),
              displayName: participant.displayName.trim(),
              organizationName: trimmed(participant.organizationName) || null,
              email: trimmed(participant.email) || null,
            }),
          ),
        }),
        signal,
      }),
    ),

  /**
   * Meeting details are an append-only sub-resource of a calendar entry (not for Project entries): every
   * add* call contributes one more item, attributed to its author, and the full accumulated record comes
   * back from each call plus from `get`.
   */
  details: {
    /** null when no details have been recorded yet (404). */
    get: async (calendarEntryId: string, signal?: AbortSignal) => {
      const payload = await requestInternalJsonOrNotFound(
        API_PATHS.calendar.details(calendarEntryId),
        { signal },
      );
      return payload === null ? null : parseMeetingDetails(payload);
    },

    addNote: async (
      calendarEntryId: string,
      content: string,
      signal?: AbortSignal,
    ) =>
      parseMeetingDetails(
        await requestInternalJson(
          API_PATHS.calendar.detailsNotes(calendarEntryId),
          { method: "POST", body: jsonBody({ content }), signal },
        ),
      ),

    addDiscussionPoint: async (
      calendarEntryId: string,
      content: string,
      signal?: AbortSignal,
    ) =>
      parseMeetingDetails(
        await requestInternalJson(
          API_PATHS.calendar.detailsDiscussionPoints(calendarEntryId),
          { method: "POST", body: jsonBody({ content }), signal },
        ),
      ),

    addDecision: async (
      calendarEntryId: string,
      content: string,
      signal?: AbortSignal,
    ) =>
      parseMeetingDetails(
        await requestInternalJson(
          API_PATHS.calendar.detailsDecisions(calendarEntryId),
          { method: "POST", body: jsonBody({ content }), signal },
        ),
      ),

    addActionItem: async (
      calendarEntryId: string,
      input: MeetingActionItemAddInput,
      signal?: AbortSignal,
    ) =>
      parseMeetingDetails(
        await requestInternalJson(
          API_PATHS.calendar.detailsActionItems(calendarEntryId),
          {
            method: "POST",
            body: jsonBody({
              description: input.description,
              ownerEmployeeId: input.ownerEmployeeId ?? null,
              dueDate: input.dueDate ?? null,
            }),
            signal,
          },
        ),
      ),
  },
} as const;
