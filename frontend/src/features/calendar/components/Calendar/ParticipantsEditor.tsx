"use client";

import { useMemo, useState } from "react";
import { FiSearch } from "react-icons/fi";
import { api, describeApiError, isStaleVersionError } from "@/shared/lib/api";
import type {
  CalendarEntryDetail,
  CalendarParticipantRole,
  ProfileListItem,
} from "@/shared/lib/api";
import { CALENDAR_PARTICIPANT_ROLES } from "@/shared/lib/api/types/calendar.types";
import { Notice } from "@/shared/components/data-panels/Notice";
import { Avatar } from "@/shared/components/ui";

const inputClass =
  "rounded border p-2 outline-none focus:border-asquare-primary";

interface InternalRow {
  employeeId: string;
  displayName: string;
  role: CalendarParticipantRole;
}

interface ExternalRow {
  externalParticipantId: string | null;
  displayName: string;
  organizationName: string;
  email: string;
}

/**
 * PUT /calendar/{id}/participants replaces both lists in full and needs the entry's rowVersion. It requires at
 * least one Organizer, and external participants exist only on client meetings.
 */
export function ParticipantsEditor({
  entry,
  people,
  onSaved,
  onCancel,
  onStale,
}: {
  entry: CalendarEntryDetail;
  people: ProfileListItem[];
  onSaved: (entry: CalendarEntryDetail) => void;
  onCancel: () => void;
  onStale: () => Promise<void> | void;
}) {
  const [internal, setInternal] = useState<InternalRow[]>(
    entry.internalParticipants.map((participant) => ({
      employeeId: participant.employeeId,
      displayName: participant.displayName,
      role: participant.participantRole,
    })),
  );
  const [external, setExternal] = useState<ExternalRow[]>(
    entry.externalParticipants.map((participant) => ({
      externalParticipantId: participant.externalParticipantId,
      displayName: participant.displayName,
      organizationName: participant.organizationName ?? "",
      email: participant.email ?? "",
    })),
  );
  const [addSearch, setAddSearch] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const available = useMemo(() => {
    const needle = addSearch.trim().toLowerCase();
    return people
      .filter((person) => !internal.some((row) => row.employeeId === person.employeeId))
      .filter((person) => !needle || person.displayName.toLowerCase().includes(needle));
  }, [people, internal, addSearch]);

  const addParticipant = (person: ProfileListItem) => {
    setInternal((current) => [
      ...current,
      { employeeId: person.employeeId, displayName: person.displayName, role: "Attendee" },
    ]);
    setAddSearch("");
  };

  const save = async () => {
    setError(null);
    if (!internal.some((row) => row.role === "Organizer")) {
      return setError("A meeting needs at least one organizer.");
    }
    if (external.some((row) => !row.displayName.trim())) {
      return setError("Each client-side participant needs a name.");
    }
    setSaving(true);
    try {
      onSaved(
        await api.calendar.putParticipants(entry.id, {
          rowVersion: entry.rowVersion,
          internalParticipants: internal.map((row) => ({
            employeeId: row.employeeId,
            participantRole: row.role,
          })),
          externalParticipants: external.map((row) => ({
            externalParticipantId: row.externalParticipantId,
            displayName: row.displayName,
            organizationName: row.organizationName,
            email: row.email,
          })),
        }),
      );
    } catch (caught) {
      setError(describeApiError(caught, "Participants could not be saved."));
      if (isStaleVersionError(caught)) {
        await onStale();
      }
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="space-y-3 rounded-lg border border-asquare-border p-3 text-xs">
      {error && <Notice tone="error">{error}</Notice>}

      <ul className="space-y-1.5">
        {internal.map((row) => (
          <li key={row.employeeId} className="flex items-center gap-2">
            <Avatar name={row.displayName} employeeId={row.employeeId} size="sm" />
            <span className="flex-1 font-medium text-primary">
              {row.displayName}
            </span>
            <select
              aria-label={`Role for ${row.displayName}`}
              value={row.role}
              onChange={(event) =>
                setInternal((current) =>
                  current.map((item) =>
                    item.employeeId === row.employeeId
                      ? {
                          ...item,
                          role: event.target.value as CalendarParticipantRole,
                        }
                      : item,
                  ),
                )
              }
              className={inputClass}
            >
              {CALENDAR_PARTICIPANT_ROLES.map((role) => (
                <option key={role}>{role}</option>
              ))}
            </select>
            <button
              type="button"
              aria-label={`Remove ${row.displayName}`}
              onClick={() =>
                setInternal((current) =>
                  current.filter((item) => item.employeeId !== row.employeeId),
                )
              }
              className="text-subtle hover:text-muted"
            >
              x
            </button>
          </li>
        ))}
      </ul>

      <div className="rounded-lg border border-asquare-border bg-asquare-muted/20 p-2">
        <div className="relative mb-2">
          <FiSearch aria-hidden className="pointer-events-none absolute left-2 top-1/2 -translate-y-1/2 text-subtle" />
          <input
            placeholder="Search people to add"
            value={addSearch}
            onChange={(event) => setAddSearch(event.target.value)}
            className="w-full rounded-lg border border-asquare-input bg-asquare-panel py-1.5 pl-7 pr-2 text-xs text-primary outline-none focus:border-asquare-primary"
          />
        </div>
        <div className="max-h-40 space-y-0.5 overflow-y-auto">
          {available.length === 0 ? (
            <p className="px-1 py-2 text-subtle">No matching people.</p>
          ) : (
            available.map((person) => (
              <button
                key={person.employeeId}
                type="button"
                onClick={() => addParticipant(person)}
                className="flex w-full items-center gap-2 rounded-lg px-2 py-1.5 text-left text-xs text-muted transition-colors duration-150 hover:bg-asquare-primary/5 hover:text-primary"
              >
                <Avatar name={person.displayName} employeeId={person.employeeId} size="sm" />
                <span className="min-w-0 flex-1 truncate font-medium">{person.displayName}</span>
              </button>
            ))
          )}
        </div>
      </div>

      {entry.entryType === "ClientMeeting" && (
        <div className="space-y-2 border-t pt-3">
          <p className="font-medium text-primary">Client-side participants</p>
          {external.map((row, index) => (
            <div
              key={row.externalParticipantId ?? `new-${index}`}
              className="grid grid-cols-[1fr_1fr_1fr_auto] gap-2"
            >
              <input
                placeholder="Name"
                value={row.displayName}
                onChange={(event) =>
                  setExternal((current) =>
                    current.map((item, i) =>
                      i === index
                        ? { ...item, displayName: event.target.value }
                        : item,
                    ),
                  )
                }
                className={inputClass}
              />
              <input
                placeholder="Organization"
                value={row.organizationName}
                onChange={(event) =>
                  setExternal((current) =>
                    current.map((item, i) =>
                      i === index
                        ? { ...item, organizationName: event.target.value }
                        : item,
                    ),
                  )
                }
                className={inputClass}
              />
              <input
                type="email"
                placeholder="Email"
                value={row.email}
                onChange={(event) =>
                  setExternal((current) =>
                    current.map((item, i) =>
                      i === index
                        ? { ...item, email: event.target.value }
                        : item,
                    ),
                  )
                }
                className={inputClass}
              />
              <button
                type="button"
                aria-label="Remove participant"
                onClick={() =>
                  setExternal((current) =>
                    current.filter((_, i) => i !== index),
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
              setExternal((current) => [
                ...current,
                {
                  externalParticipantId: null,
                  displayName: "",
                  organizationName: "",
                  email: "",
                },
              ])
            }
            className="font-semibold text-asquare-accent"
          >
            + Add participant
          </button>
        </div>
      )}

      <div className="flex justify-end gap-2">
        <button
          type="button"
          onClick={onCancel}
          className="rounded border border-asquare-input px-3 py-1.5 font-semibold text-muted hover:bg-asquare-primary/10"
        >
          Cancel
        </button>
        <button
          type="button"
          onClick={save}
          disabled={saving}
          className="rounded bg-asquare-primary px-3 py-1.5 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:opacity-60"
        >
          {saving ? "Saving..." : "Save participants"}
        </button>
      </div>
    </div>
  );
}
