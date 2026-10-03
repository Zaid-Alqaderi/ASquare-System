"use client";

import { useState } from "react";
import { Badge } from "@/shared/components/ui";
import { api, describeApiError, isStaleVersionError } from "@/shared/lib/api";
import type { CalendarEntryDetail, ProfileListItem } from "@/shared/lib/api";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import { formatInstant } from "@/shared/components/data-panels/format";
import { CalendarEntryFormModal } from "./CalendarEntryFormModal";
import { MeetingDetailsSection } from "./MeetingDetailsSection";
import { ParticipantsEditor } from "./ParticipantsEditor";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import {
  canManageCalendarEntry,
  canManageMeetingDetails,
} from "@/shared/lib/authorization";
import {
  ENTRY_TYPE_LABEL,
  LOCATION_LABEL,
  STATUS_TONE,
  canArchiveEntry,
  canCancelEntry,
  canEditEntry,
  canEditParticipants,
  canRestoreEntry,
  formatWhen,
  hasMeetingDetails,
  isProject,
} from "./calendar.utils";

const buttonClass =
  "rounded border border-asquare-input px-3 py-1.5 text-xs font-semibold text-primary hover:bg-asquare-primary/10 disabled:opacity-50";

export function CalendarEntryDetailModal({
  initial,
  people,
  nameOf,
  myEmployeeId,
  onClose,
  onChanged,
}: {
  initial: CalendarEntryDetail;
  people: ProfileListItem[];
  nameOf: (employeeId: string | null | undefined) => string;
  myEmployeeId: string | null;
  onClose: () => void;
  onChanged: (entry: CalendarEntryDetail) => void;
}) {
  const permissions = useEffectivePermissions();
  const [entry, setEntry] = useState(initial);
  const mayManage = canManageCalendarEntry(permissions, entry);
  const mayManageDetails = canManageMeetingDetails(permissions, entry);
  const [editing, setEditing] = useState(false);
  const [editingParticipants, setEditingParticipants] = useState(false);
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const accept = (updated: CalendarEntryDetail) => {
    setEntry(updated);
    onChanged(updated);
  };

  /** Re-fetches the entry so the next mutation carries the current rowVersion. */
  const reload = async () => {
    try {
      const fresh = await api.calendar.byId(entry.id);
      if (fresh) accept(fresh);
    } catch {
      /* the original message stays on screen */
    }
  };

  const lifecycle = async (key: "cancel" | "archive" | "restore") => {
    setBusy(key);
    setError(null);
    try {
      accept(
        await api.calendar[key](entry.id, { rowVersion: entry.rowVersion }),
      );
    } catch (caught) {
      setError(describeApiError(caught, "That action failed."));
      if (isStaleVersionError(caught)) await reload();
    } finally {
      setBusy(null);
    }
  };

  const project = isProject(entry);

  return (
    <>
      <Modal
        wide
        onClose={onClose}
        title={
          <span className="flex flex-wrap items-center gap-2">
            {entry.title}
            <Badge tone="violet">{ENTRY_TYPE_LABEL[entry.entryType]}</Badge>
            <Badge tone={STATUS_TONE[entry.status]}>{entry.status}</Badge>
            {entry.projectScope && (
              <Badge tone="slate">
                {entry.projectScope === "CompanyWide"
                  ? "Company-wide"
                  : "Department"}
              </Badge>
            )}
          </span>
        }
      >
        <div className="mt-4 space-y-5 text-xs">
          {error && <Notice tone="error">{error}</Notice>}

          <div className="grid gap-3 sm:grid-cols-2">
            <Field label="When">{formatWhen(entry)}</Field>
            {!project && (
              <Field label="Where">
                {entry.locationText && (
                  <span className="block">{entry.locationText}</span>
                )}
                {entry.onlineMeetingUrl && (
                  <a
                    href={entry.onlineMeetingUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="block break-all text-asquare-accent hover:underline"
                  >
                    {entry.onlineMeetingUrl}
                  </a>
                )}
                {!entry.locationText &&
                  !entry.onlineMeetingUrl &&
                  LOCATION_LABEL[entry.locationType]}
              </Field>
            )}
            {entry.department && (
              <Field label="Department">{entry.department.name}</Field>
            )}
            {entry.clientNameSnapshot && (
              <Field label="Client">{entry.clientNameSnapshot}</Field>
            )}
            <Field label="Created by">
              {entry.createdBy.displayName} - {formatInstant(entry.createdAt)}
            </Field>
            {entry.cancelledAt && (
              <Field label="Cancelled">
                {formatInstant(entry.cancelledAt)}
                {entry.cancelledBy && ` by ${entry.cancelledBy.displayName}`}
              </Field>
            )}
            {entry.archivedAt && (
              <Field label="Archived">
                {formatInstant(entry.archivedAt)}
                {entry.archivedBy && ` by ${entry.archivedBy.displayName}`}
              </Field>
            )}
          </div>

          {entry.description && (
            <p className="whitespace-pre-wrap rounded-md bg-asquare-muted p-3 text-primary">
              {entry.description}
            </p>
          )}

          {hasMeetingDetails(entry) && (
            <button
              type="button"
              onClick={() =>
                document
                  .getElementById(`meeting-details-${entry.id}`)
                  ?.scrollIntoView({ behavior: "smooth", block: "start" })
              }
              className="flex w-full items-center justify-between rounded-lg border border-asquare-primary/30 bg-asquare-primary/10 px-4 py-3 text-left text-primary hover:bg-asquare-primary/15"
            >
              <span>
                <span className="block text-sm font-semibold">Meeting details</span>
                <span className="mt-0.5 block text-xs text-muted">
                  View the summary, discussion points, decisions and action items.
                </span>
              </span>
              <span className="text-xs font-semibold text-asquare-accent">
                {mayManageDetails && entry.status === "Scheduled" ? "View or add" : "View"}
              </span>
            </button>
          )}

          {mayManage ? <div className="flex flex-wrap gap-2 border-y py-3">
            {canEditEntry(entry) && (
              <button
                type="button"
                className={buttonClass}
                onClick={() => setEditing(true)}
              >
                Edit
              </button>
            )}
            {canCancelEntry(entry) && (
              <button
                type="button"
                className={buttonClass}
                disabled={busy !== null}
                onClick={() => {
                  if (window.confirm(`Cancel "${entry.title}"?`))
                    void lifecycle("cancel");
                }}
              >
                {busy === "cancel" ? "Cancelling..." : "Cancel entry"}
              </button>
            )}
            {canArchiveEntry(entry) && (
              <button
                type="button"
                className={buttonClass}
                disabled={busy !== null}
                onClick={() => void lifecycle("archive")}
              >
                {busy === "archive" ? "Archiving..." : "Archive"}
              </button>
            )}
            {canRestoreEntry(entry) && (
              <button
                type="button"
                className={buttonClass}
                disabled={busy !== null}
                onClick={() => void lifecycle("restore")}
              >
                {busy === "restore" ? "Restoring..." : "Restore"}
              </button>
            )}
          </div> : null}

          {!project && (
            <section className="space-y-2">
              <div className="flex items-center justify-between">
                <h4 className="text-sm font-semibold text-primary">
                  Participants (
                  {entry.internalParticipants.length +
                    entry.externalParticipants.length}
                  )
                </h4>
                {mayManage && canEditParticipants(entry) && !editingParticipants && (
                  <button
                    type="button"
                    className={buttonClass}
                    onClick={() => setEditingParticipants(true)}
                  >
                    Edit participants
                  </button>
                )}
              </div>
              {editingParticipants ? (
                <ParticipantsEditor
                  entry={entry}
                  people={people}
                  onCancel={() => setEditingParticipants(false)}
                  onStale={async () => {
                    setEditingParticipants(false);
                    await reload();
                  }}
                  onSaved={(saved) => {
                    accept(saved);
                    setEditingParticipants(false);
                  }}
                />
              ) : (
                <ul className="grid gap-1.5 sm:grid-cols-2">
                  {entry.internalParticipants.map((participant) => (
                    <li
                      key={participant.participantId}
                      className="flex items-center gap-2"
                    >
                      <span className="font-medium text-primary">
                        {participant.displayName}
                      </span>
                      <Badge
                        tone={
                          participant.participantRole === "Organizer"
                            ? "teal"
                            : "slate"
                        }
                      >
                        {participant.participantRole}
                      </Badge>
                    </li>
                  ))}
                  {entry.externalParticipants.map((participant) => (
                    <li
                      key={participant.externalParticipantId}
                      className="flex flex-wrap items-center gap-2"
                    >
                      <span className="font-medium text-primary">
                        {participant.displayName}
                      </span>
                      <Badge tone="violet">Client</Badge>
                      <span className="text-subtle">
                        {[participant.organizationName, participant.email]
                          .filter(Boolean)
                          .join(" - ")}
                      </span>
                    </li>
                  ))}
                  {entry.internalParticipants.length +
                    entry.externalParticipants.length ===
                    0 && <li className="text-subtle">No participants.</li>}
                </ul>
              )}
            </section>
          )}

          {hasMeetingDetails(entry) && (
            <MeetingDetailsSection
              entry={entry}
              people={people}
              nameOf={nameOf}
              canManage={mayManageDetails}
            />
          )}
        </div>
      </Modal>

      {editing && (
        <CalendarEntryFormModal
          entry={entry}
          people={people}
          myEmployeeId={myEmployeeId}
          onClose={() => setEditing(false)}
          onStale={reload}
          onSaved={(saved) => {
            accept(saved);
            setEditing(false);
          }}
        />
      )}
    </>
  );
}

function Field({
  label,
  children,
}: {
  label: string;
  children: React.ReactNode;
}) {
  return (
    <div className="rounded-lg bg-asquare-muted p-3">
      <span className="block font-semibold text-muted">{label}</span>
      <span className="mt-1 block text-primary">{children}</span>
    </div>
  );
}
