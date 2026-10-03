"use client";

import { useEffect, useMemo, useState } from "react";
import { api, describeApiError, isStaleVersionError } from "@/shared/lib/api";
import type {
  CalendarCreateInput,
  CalendarEntryDetail,
  CalendarEntryType,
  CalendarExternalParticipantInput,
  CalendarLocationInput,
  CalendarLocationType,
  CalendarPatchInput,
  CalendarProjectScope,
  ProfileListItem,
} from "@/shared/lib/api";
import {
  CALENDAR_ENTRY_TYPES,
  CALENDAR_LOCATION_TYPES,
  CALENDAR_PROJECT_SCOPES,
} from "@/shared/lib/api/types/calendar.types";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import { SEEDED_DEPARTMENTS } from "@/shared/components/data-panels/departments";
import {
  instantToLocalInput,
  isIanaTimeZoneId,
  localInputToInstant,
  localTimeZoneId,
} from "@/shared/components/data-panels/format";
import { ENTRY_TYPE_LABEL, LOCATION_LABEL, isProject } from "./calendar.utils";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import {
  calendarCreateDepartmentIds,
  canCreateCalendarEntryType,
  canCreateCompanyWideCalendarProject,
} from "@/shared/lib/authorization";

const inputClass =
  "mt-1 w-full rounded border p-2 outline-none focus:border-asquare-primary";

interface FormState {
  entryType: CalendarEntryType;
  title: string;
  description: string;
  projectScope: CalendarProjectScope;
  departmentId: string;
  clientName: string;
  isAllDay: boolean;
  startDate: string;
  endDate: string;
  startsAtLocal: string;
  endsAtLocal: string;
  timeZoneId: string;
  locationType: CalendarLocationType;
  locationText: string;
  onlineMeetingUrl: string;
  attendeeIds: string[];
  externals: { displayName: string; organizationName: string; email: string }[];
}

const emptyState = (
  entryType: CalendarEntryType,
  date?: string,
): FormState => ({
  entryType,
  title: "",
  description: "",
  projectScope: "Department",
  departmentId: SEEDED_DEPARTMENTS[0].id,
  clientName: "",
  isAllDay: false,
  startDate: date ?? "",
  endDate: date ?? "",
  startsAtLocal: date ? `${date}T09:00` : "",
  endsAtLocal: date ? `${date}T10:00` : "",
  timeZoneId: localTimeZoneId(),
  locationType: "Unspecified",
  locationText: "",
  onlineMeetingUrl: "",
  attendeeIds: [],
  externals: [],
});

function stateFromEntry(entry: CalendarEntryDetail): FormState {
  return {
    ...emptyState(entry.entryType),
    title: entry.title,
    description: entry.description ?? "",
    projectScope: entry.projectScope ?? "Department",
    departmentId: entry.department?.id ?? SEEDED_DEPARTMENTS[0].id,
    clientName: entry.clientNameSnapshot ?? "",
    isAllDay: entry.isAllDay,
    startDate: entry.startDate ?? "",
    endDate: entry.endDate ?? "",
    startsAtLocal: entry.startsAt ? instantToLocalInput(entry.startsAt) : "",
    endsAtLocal: entry.endsAt ? instantToLocalInput(entry.endsAt) : "",
    timeZoneId: entry.timeZoneId ?? localTimeZoneId(),
    locationType: entry.locationType,
    locationText: entry.locationText ?? "",
    onlineMeetingUrl: entry.onlineMeetingUrl ?? "",
  };
}

/** The first problem with the form, or null. The backend re-validates everything; this just saves a round trip. */
function validate(form: FormState, editing: boolean): string | null {
  if (!form.title.trim()) return "A title is required.";
  if (form.title.trim().length > 200)
    return "The title must be 200 characters or fewer.";

  if (form.entryType === "Project") {
    if (form.projectScope === "Department" && !form.departmentId) {
      return "Choose a department for this project.";
    }
    if (!form.startDate || !form.endDate)
      return "Choose the project's start and end dates.";
    if (form.endDate < form.startDate)
      return "The end date must be on or after the start date.";
    return null;
  }

  if (form.entryType === "DepartmentMeeting" && !form.departmentId) {
    return "Choose a department for this meeting.";
  }

  if (form.entryType === "ClientMeeting" && !form.clientName.trim()) {
    return "A client name is required for client meetings.";
  }
  if (form.isAllDay) {
    if (!form.startDate || !form.endDate)
      return "Choose the start and end dates.";
    if (form.endDate < form.startDate)
      return "The end date must be on or after the start date.";
  } else {
    if (!form.startsAtLocal || !form.endsAtLocal)
      return "Choose the start and end times.";
    if (new Date(form.endsAtLocal) <= new Date(form.startsAtLocal)) {
      return "The end time must be after the start time.";
    }
    if (!isIanaTimeZoneId(form.timeZoneId)) {
      return "Enter a recognized IANA time zone, such as Asia/Amman or Etc/UTC.";
    }
  }

  const needsText =
    form.locationType === "Physical" || form.locationType === "Hybrid";
  const needsUrl =
    form.locationType === "Online" || form.locationType === "Hybrid";
  if (needsText && !form.locationText.trim()) return "Enter the location.";
  if (needsUrl && !/^https:\/\//i.test(form.onlineMeetingUrl.trim())) {
    return "The online meeting link must start with https://.";
  }
  if (!editing && form.externals.some((person) => !person.displayName.trim())) {
    return "Each external participant needs a name.";
  }
  return null;
}

function toLocation(form: FormState): CalendarLocationInput {
  switch (form.locationType) {
    case "Physical":
      return { locationType: "Physical", locationText: form.locationText };
    case "Online":
      return {
        locationType: "Online",
        onlineMeetingUrl: form.onlineMeetingUrl,
      };
    case "Hybrid":
      return {
        locationType: "Hybrid",
        locationText: form.locationText,
        onlineMeetingUrl: form.onlineMeetingUrl,
      };
    default:
      return { locationType: "Unspecified" };
  }
}

function toCreateInput(form: FormState): CalendarCreateInput {
  if (form.entryType === "Project") {
    const base = {
      entryType: "Project" as const,
      title: form.title,
      description: form.description,
      startDate: form.startDate,
      endDate: form.endDate,
    };
    return form.projectScope === "Department"
      ? { ...base, projectScope: "Department", departmentId: form.departmentId }
      : { ...base, projectScope: "CompanyWide" };
  }

  const base = {
    title: form.title,
    description: form.description,
    when: form.isAllDay
      ? {
          isAllDay: true as const,
          startDate: form.startDate,
          endDate: form.endDate,
        }
      : {
          isAllDay: false as const,
          startsAt: localInputToInstant(form.startsAtLocal),
          endsAt: localInputToInstant(form.endsAtLocal),
          timeZoneId: form.timeZoneId.trim(),
        },
    location: toLocation(form),
    internalParticipants: form.attendeeIds.map((employeeId) => ({
      employeeId,
      participantRole: "Attendee" as const,
    })),
  };

  switch (form.entryType) {
    case "DepartmentMeeting":
      return {
        ...base,
        entryType: "DepartmentMeeting",
        departmentId: form.departmentId,
      };
    case "ClientMeeting":
      return {
        ...base,
        entryType: "ClientMeeting",
        clientNameSnapshot: form.clientName,
        externalParticipants: form.externals.map(
          (person): CalendarExternalParticipantInput => ({
            displayName: person.displayName,
            organizationName: person.organizationName,
            email: person.email,
          }),
        ),
      };
    case "OnSiteMeeting":
      return { ...base, entryType: "OnSiteMeeting" };
    default:
      return { ...base, entryType: "EventDate" };
  }
}

/**
 * Sends only what changed, but each group as a whole. The backend merges a PATCH onto the stored entry, so switching
 * all-day/timed needs the complete new time shape, and changing the location needs all three location properties
 * (the ones that do not apply as null) or the merged result would be invalid.
 */
function toPatch(
  entry: CalendarEntryDetail,
  initial: FormState,
  form: FormState,
): CalendarPatchInput | null {
  const patch: CalendarPatchInput = { rowVersion: entry.rowVersion };
  let changed = false;

  if (form.title.trim() !== initial.title.trim()) {
    patch.title = form.title.trim();
    changed = true;
  }
  if (form.description.trim() !== initial.description.trim()) {
    patch.description = form.description.trim() || null;
    changed = true;
  }

  if (isProject(entry)) {
    if (form.startDate !== initial.startDate) {
      patch.startDate = form.startDate;
      changed = true;
    }
    if (form.endDate !== initial.endDate) {
      patch.endDate = form.endDate;
      changed = true;
    }
    return changed ? patch : null;
  }

  if (
    entry.entryType === "ClientMeeting" &&
    form.clientName.trim() !== initial.clientName.trim()
  ) {
    patch.clientNameSnapshot = form.clientName.trim();
    changed = true;
  }

  const timeChanged =
    form.isAllDay !== initial.isAllDay ||
    (form.isAllDay
      ? form.startDate !== initial.startDate || form.endDate !== initial.endDate
      : form.startsAtLocal !== initial.startsAtLocal ||
        form.endsAtLocal !== initial.endsAtLocal ||
        form.timeZoneId.trim() !== initial.timeZoneId.trim());
  if (timeChanged) {
    patch.isAllDay = form.isAllDay;
    if (form.isAllDay) {
      patch.startDate = form.startDate;
      patch.endDate = form.endDate;
    } else {
      patch.startsAt = localInputToInstant(form.startsAtLocal);
      patch.endsAt = localInputToInstant(form.endsAtLocal);
      patch.timeZoneId = form.timeZoneId.trim();
    }
    changed = true;
  }

  const locationChanged =
    form.locationType !== initial.locationType ||
    form.locationText.trim() !== initial.locationText.trim() ||
    form.onlineMeetingUrl.trim() !== initial.onlineMeetingUrl.trim();
  if (locationChanged) {
    const usesText =
      form.locationType === "Physical" || form.locationType === "Hybrid";
    const usesUrl =
      form.locationType === "Online" || form.locationType === "Hybrid";
    patch.locationType = form.locationType;
    patch.locationText = usesText ? form.locationText.trim() : null;
    patch.onlineMeetingUrl = usesUrl ? form.onlineMeetingUrl.trim() : null;
    changed = true;
  }

  return changed ? patch : null;
}

/**
 * Create (with `entryType`) or edit (with `entry`). The fields shown follow the backend's per-entryType allowlist:
 * a Project is an all-day date range with a scope, a meeting-like entry has times, a location and participants.
 * Editing sends the entry's rowVersion; participants are edited separately from the detail view.
 */
export function CalendarEntryFormModal({
  entry,
  entryType: initialType = "DepartmentMeeting",
  defaultDate,
  people,
  myEmployeeId,
  onClose,
  onSaved,
  onStale,
}: {
  entry?: CalendarEntryDetail;
  entryType?: CalendarEntryType;
  defaultDate?: string;
  people: ProfileListItem[];
  myEmployeeId: string | null;
  onClose: () => void;
  onSaved: (entry: CalendarEntryDetail) => void;
  onStale?: () => Promise<void> | void;
}) {
  const permissions = useEffectivePermissions();
  const allowedTypes = CALENDAR_ENTRY_TYPES.filter((type) =>
    canCreateCalendarEntryType(permissions, type),
  );
  const authorizedInitialType = allowedTypes.includes(initialType)
    ? initialType
    : (allowedTypes[0] ?? initialType);
  const initialDepartmentIds = calendarCreateDepartmentIds(
    permissions,
    authorizedInitialType,
  );
  const initial = useMemo(
    () => {
      if (entry) return stateFromEntry(entry);
      const state = emptyState(authorizedInitialType, defaultDate);
      if (initialDepartmentIds !== null) {
        state.departmentId =
          SEEDED_DEPARTMENTS.find((department) =>
            initialDepartmentIds.has(department.id),
          )?.id ?? "";
      }
      return state;
    },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [],
  );
  const [form, setForm] = useState<FormState>(initial);
  const [attendeeSearch, setAttendeeSearch] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const editing = entry !== undefined;
  const project = form.entryType === "Project";
  const allowedDepartmentIds = calendarCreateDepartmentIds(
    permissions,
    form.entryType,
  );
  const allowedDepartments =
    allowedDepartmentIds === null
      ? SEEDED_DEPARTMENTS
      : SEEDED_DEPARTMENTS.filter((department) =>
          allowedDepartmentIds.has(department.id),
        );
  const set = <K extends keyof FormState>(key: K, value: FormState[K]) =>
    setForm((current) => ({ ...current, [key]: value }));

  // Permissions arrive after the modal's first render. Reconcile the stored value once they do so a visibly
  // selected department is also the UUID submitted to the API (and keep a Head inside their authorized scope).
  useEffect(() => {
    if (entry || permissions === null) return;
    const needsDepartment =
      form.entryType === "DepartmentMeeting" ||
      (form.entryType === "Project" && form.projectScope === "Department");
    if (!needsDepartment) return;

    const departmentIds = calendarCreateDepartmentIds(permissions, form.entryType);
    const available =
      departmentIds === null
        ? SEEDED_DEPARTMENTS
        : SEEDED_DEPARTMENTS.filter((department) => departmentIds.has(department.id));
    if (
      available.length > 0 &&
      !available.some((department) => department.id === form.departmentId)
    ) {
      setForm((current) => ({ ...current, departmentId: available[0].id }));
    }
  }, [entry, form.departmentId, form.entryType, form.projectScope, permissions]);

  const candidates = useMemo(() => {
    const needle = attendeeSearch.trim().toLowerCase();
    return people
      .filter((person) => person.employeeId !== myEmployeeId)
      .filter(
        (person) =>
          !needle || person.displayName.toLowerCase().includes(needle),
      );
  }, [people, attendeeSearch, myEmployeeId]);

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);
    const problem = validate(form, editing);
    if (problem) return setError(problem);

    setSaving(true);
    try {
      if (entry) {
        const patch = toPatch(entry, initial, form);
        if (!patch) {
          onClose();
          return;
        }
        onSaved(await api.calendar.patch(entry.id, patch));
      } else {
        onSaved(await api.calendar.create(toCreateInput(form)));
      }
    } catch (caught) {
      setError(describeApiError(caught, "The entry could not be saved."));
      if (isStaleVersionError(caught)) {
        await onStale?.();
      }
    } finally {
      setSaving(false);
    }
  };

  const needsText =
    form.locationType === "Physical" || form.locationType === "Hybrid";
  const needsUrl =
    form.locationType === "Online" || form.locationType === "Hybrid";

  return (
    <Modal
      title={
        editing
          ? `Edit ${ENTRY_TYPE_LABEL[form.entryType].toLowerCase()}`
          : `New ${ENTRY_TYPE_LABEL[form.entryType].toLowerCase()}`
      }
      onClose={onClose}
    >
      <form onSubmit={submit} className="mt-4 space-y-3 text-xs">
        {error && <Notice tone="error">{error}</Notice>}

        {!editing && (
          <label className="block font-medium text-primary">
            Type
            <select
              required
              value={form.entryType}
              onChange={(event) => {
                const entryType = event.target.value as CalendarEntryType;
                const departmentIds = calendarCreateDepartmentIds(
                  permissions,
                  entryType,
                );
                const departmentId =
                  departmentIds === null
                    ? form.departmentId
                    : (SEEDED_DEPARTMENTS.find((department) =>
                        departmentIds.has(department.id),
                      )?.id ?? "");
                setForm((current) => ({
                  ...current,
                  entryType,
                  departmentId,
                }));
              }}
              className={inputClass}
            >
              {allowedTypes.map((type) => (
                <option key={type} value={type}>
                  {ENTRY_TYPE_LABEL[type]}
                </option>
              ))}
            </select>
          </label>
        )}

        <label className="block font-medium text-primary">
          Title
          <input
            required
            maxLength={200}
            value={form.title}
            onChange={(event) => set("title", event.target.value)}
            className={inputClass}
          />
        </label>
        <label className="block font-medium text-primary">
          Description
          <textarea
            rows={2}
            maxLength={4000}
            value={form.description}
            onChange={(event) => set("description", event.target.value)}
            className={inputClass}
          />
        </label>

        {project ? (
          <>
            {!editing && (
              <div className="grid grid-cols-2 gap-3">
                <label className="font-medium text-primary">
                  Scope
                  <select
                    value={form.projectScope}
                    onChange={(event) =>
                      set(
                        "projectScope",
                        event.target.value as CalendarProjectScope,
                      )
                    }
                    className={inputClass}
                  >
                    {CALENDAR_PROJECT_SCOPES.filter(
                      (scope) =>
                        scope !== "CompanyWide" ||
                        canCreateCompanyWideCalendarProject(permissions),
                    ).map((scope) => (
                      <option key={scope} value={scope}>
                        {scope === "CompanyWide"
                          ? "Company-wide"
                          : "Department"}
                      </option>
                    ))}
                  </select>
                </label>
                {form.projectScope === "Department" && (
                  <DepartmentSelect
                    value={form.departmentId}
                    onChange={(value) => set("departmentId", value)}
                    departments={allowedDepartments}
                  />
                )}
              </div>
            )}
            <div className="grid grid-cols-2 gap-3">
              <label className="font-medium text-primary">
                Start date
                <input
                  required
                  type="date"
                  value={form.startDate}
                  onChange={(event) => set("startDate", event.target.value)}
                  className={inputClass}
                />
              </label>
              <label className="font-medium text-primary">
                End date
                <input
                  required
                  type="date"
                  value={form.endDate}
                  min={form.startDate || undefined}
                  onChange={(event) => set("endDate", event.target.value)}
                  className={inputClass}
                />
              </label>
            </div>
          </>
        ) : (
          <>
            {form.entryType === "DepartmentMeeting" && !editing && (
              <DepartmentSelect
                value={form.departmentId}
                onChange={(value) => set("departmentId", value)}
                departments={allowedDepartments}
              />
            )}
            {form.entryType === "ClientMeeting" && (
              <label className="block font-medium text-primary">
                Client name
                <input
                  required
                  maxLength={200}
                  value={form.clientName}
                  onChange={(event) => set("clientName", event.target.value)}
                  className={inputClass}
                />
              </label>
            )}

            <label className="flex items-center gap-2 font-medium text-primary">
              <input
                type="checkbox"
                checked={form.isAllDay}
                onChange={(event) => set("isAllDay", event.target.checked)}
              />
              All-day
            </label>
            {form.isAllDay ? (
              <div className="grid grid-cols-2 gap-3">
                <label className="font-medium text-primary">
                  Start date
                  <input
                    required
                    type="date"
                    value={form.startDate}
                    onChange={(event) => set("startDate", event.target.value)}
                    className={inputClass}
                  />
                </label>
                <label className="font-medium text-primary">
                  End date
                  <input
                    required
                    type="date"
                    value={form.endDate}
                    min={form.startDate || undefined}
                    onChange={(event) => set("endDate", event.target.value)}
                    className={inputClass}
                  />
                </label>
              </div>
            ) : (
              <>
                <div className="grid grid-cols-2 gap-3">
                  <label className="font-medium text-primary">
                    Starts (your local time)
                    <input
                      required
                      type="datetime-local"
                      value={form.startsAtLocal}
                      onChange={(event) =>
                        set("startsAtLocal", event.target.value)
                      }
                      className={inputClass}
                    />
                  </label>
                  <label className="font-medium text-primary">
                    Ends (your local time)
                    <input
                      required
                      type="datetime-local"
                      value={form.endsAtLocal}
                      min={form.startsAtLocal || undefined}
                      onChange={(event) =>
                        set("endsAtLocal", event.target.value)
                      }
                      className={inputClass}
                    />
                  </label>
                </div>
                <label className="block font-medium text-primary">
                  Time zone (IANA id)
                  <input
                    required
                    maxLength={64}
                    value={form.timeZoneId}
                    onChange={(event) => set("timeZoneId", event.target.value)}
                    className={inputClass}
                  />
                </label>
              </>
            )}

            <label className="block font-medium text-primary">
              Location
              <select
                required
                value={form.locationType}
                onChange={(event) =>
                  set(
                    "locationType",
                    event.target.value as CalendarLocationType,
                  )
                }
                className={inputClass}
              >
                {CALENDAR_LOCATION_TYPES.map((type) => (
                  <option key={type} value={type}>
                    {LOCATION_LABEL[type]}
                  </option>
                ))}
              </select>
            </label>
            {needsText && (
              <label className="block font-medium text-primary">
                Place
                <input
                  required
                  maxLength={500}
                  value={form.locationText}
                  onChange={(event) => set("locationText", event.target.value)}
                  className={inputClass}
                />
              </label>
            )}
            {needsUrl && (
              <label className="block font-medium text-primary">
                Online meeting link (https)
                <input
                  required
                  type="url"
                  maxLength={2000}
                  placeholder="https://"
                  value={form.onlineMeetingUrl}
                  onChange={(event) =>
                    set("onlineMeetingUrl", event.target.value)
                  }
                  className={inputClass}
                />
              </label>
            )}

            {!editing && (
              <fieldset className="rounded border p-3">
                <legend className="px-1 font-medium text-primary">
                  Attendees ({form.attendeeIds.length}) - you are added as
                  organizer
                </legend>
                <input
                  placeholder="Search people"
                  value={attendeeSearch}
                  onChange={(event) => setAttendeeSearch(event.target.value)}
                  className="mb-2 w-full rounded border p-2 outline-none focus:border-asquare-primary"
                />
                <div className="max-h-32 space-y-1 overflow-y-auto">
                  {candidates.map((person) => (
                    <label
                      key={person.employeeId}
                      className="flex cursor-pointer items-center gap-2 rounded px-1 py-0.5 hover:bg-asquare-primary/10"
                    >
                      <input
                        type="checkbox"
                        checked={form.attendeeIds.includes(person.employeeId)}
                        onChange={() =>
                          set(
                            "attendeeIds",
                            form.attendeeIds.includes(person.employeeId)
                              ? form.attendeeIds.filter(
                                  (id) => id !== person.employeeId,
                                )
                              : [...form.attendeeIds, person.employeeId],
                          )
                        }
                      />
                      {person.displayName}
                    </label>
                  ))}
                  {candidates.length === 0 && (
                    <p className="text-subtle">No matching people.</p>
                  )}
                </div>
              </fieldset>
            )}

            {!editing && form.entryType === "ClientMeeting" && (
              <fieldset className="space-y-2 rounded border p-3">
                <legend className="px-1 font-medium text-primary">
                  Client-side participants
                </legend>
                {form.externals.map((person, index) => (
                  <div
                    key={index}
                    className="grid grid-cols-[1fr_1fr_1fr_auto] gap-2"
                  >
                    <input
                      required
                      placeholder="Name"
                      value={person.displayName}
                      onChange={(event) =>
                        set(
                          "externals",
                          form.externals.map((item, i) =>
                            i === index
                              ? { ...item, displayName: event.target.value }
                              : item,
                          ),
                        )
                      }
                      className="rounded border p-2 outline-none focus:border-asquare-primary"
                    />
                    <input
                      placeholder="Organization"
                      value={person.organizationName}
                      onChange={(event) =>
                        set(
                          "externals",
                          form.externals.map((item, i) =>
                            i === index
                              ? {
                                  ...item,
                                  organizationName: event.target.value,
                                }
                              : item,
                          ),
                        )
                      }
                      className="rounded border p-2 outline-none focus:border-asquare-primary"
                    />
                    <input
                      type="email"
                      placeholder="Email"
                      value={person.email}
                      onChange={(event) =>
                        set(
                          "externals",
                          form.externals.map((item, i) =>
                            i === index
                              ? { ...item, email: event.target.value }
                              : item,
                          ),
                        )
                      }
                      className="rounded border p-2 outline-none focus:border-asquare-primary"
                    />
                    <button
                      type="button"
                      aria-label="Remove participant"
                      onClick={() =>
                        set(
                          "externals",
                          form.externals.filter((_, i) => i !== index),
                        )
                      }
                      className="text-subtle hover:text-muted"
                    >
                      x
                    </button>
                  </div>
                ))}
                <button
                  type="button"
                  onClick={() =>
                    set("externals", [
                      ...form.externals,
                      { displayName: "", organizationName: "", email: "" },
                    ])
                  }
                  className="font-semibold text-asquare-accent"
                >
                  + Add participant
                </button>
              </fieldset>
            )}
          </>
        )}

        <div className="flex justify-end gap-2 pt-2">
          <button
            type="button"
            onClick={onClose}
            className="rounded border border-asquare-input px-4 py-2 font-medium text-muted hover:bg-asquare-primary/10"
          >
            Cancel
          </button>
          <button
            type="submit"
            disabled={saving}
            className="rounded bg-asquare-primary px-4 py-2 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:opacity-60"
          >
            {saving ? "Saving..." : editing ? "Save changes" : "Create"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

function DepartmentSelect({
  value,
  onChange,
  departments,
}: {
  value: string;
  onChange: (value: string) => void;
  departments: readonly { id: string; label: string }[];
}) {
  return (
    <label className="font-medium text-primary">
      Department
      <select
        required
        value={value}
        onChange={(event) => onChange(event.target.value)}
        className={inputClass}
      >
        {departments.map((department) => (
          <option key={department.id} value={department.id}>
            {department.label}
          </option>
        ))}
      </select>
    </label>
  );
}
