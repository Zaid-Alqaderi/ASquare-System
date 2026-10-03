"use client";

import { useCallback, useEffect, useState } from "react";
import { api, describeApiError, isStaleVersionError } from "@/shared/lib/api";
import type {
  CalendarEntryDetail,
  MeetingDetails,
  ProfileListItem,
} from "@/shared/lib/api";
import { Notice } from "@/shared/components/data-panels/Notice";
import {
  formatDateOnly,
  formatInstant,
} from "@/shared/components/data-panels/format";

const inputClass =
  "mt-1 w-full rounded border p-2 outline-none focus:border-asquare-primary";
const buttonClass =
  "rounded border border-asquare-input px-3 py-1.5 text-xs font-semibold text-primary hover:bg-asquare-primary/10 disabled:opacity-50";

interface Draft {
  summary: string;
  additionalNotes: string;
  discussionPoints: string[];
  decisions: string[];
  actionItems: {
    description: string;
    ownerEmployeeId: string;
    dueDate: string;
  }[];
}

const emptyDraft = (): Draft => ({
  summary: "",
  additionalNotes: "",
  discussionPoints: [],
  decisions: [],
  actionItems: [],
});

const draftFrom = (details: MeetingDetails): Draft => ({
  summary: details.summary ?? "",
  additionalNotes: details.additionalNotes ?? "",
  discussionPoints: details.discussionPoints.map((point) => point.content),
  decisions: details.decisions.map((decision) => decision.content),
  actionItems: details.actionItems.map((item) => ({
    description: item.description,
    ownerEmployeeId: item.ownerEmployeeId ?? "",
    dueDate: item.dueDate ?? "",
  })),
});

/**
 * Meeting details (discussion points, decisions, action items) are a sub-resource of the calendar entry at
 * /calendar/{id}/details. One record per entry: 404 until it is created (POST), then edited with PATCH + rowVersion.
 * Each collection uses replace semantics, so the whole list is sent whenever it is saved.
 */
export function MeetingDetailsSection({
  entry,
  people,
  nameOf,
  canManage,
}: {
  entry: CalendarEntryDetail;
  people: ProfileListItem[];
  nameOf: (employeeId: string | null | undefined) => string;
  canManage: boolean;
}) {
  const [details, setDetails] = useState<MeetingDetails | null>(null);
  const [loaded, setLoaded] = useState(false);
  const [draft, setDraft] = useState<Draft | null>(null);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  /** `keepMessage`: a reload after a 409 must not wipe the conflict message that triggered it. */
  const load = useCallback(
    async (keepMessage = false) => {
      try {
        setDetails(await api.calendar.details.get(entry.id));
        if (!keepMessage) setError(null);
      } catch (caught) {
        setError(
          describeApiError(caught, "Meeting details could not be loaded."),
        );
      } finally {
        setLoaded(true);
      }
    },
    [entry.id],
  );

  useEffect(() => {
    void load();
  }, [load]);

  const canEdit = canManage && entry.status === "Scheduled";

  const save = async () => {
    if (!draft) return;
    setError(null);
    setNotice(null);

    if (draft.discussionPoints.some((value) => !value.trim())) {
      return setError("Every discussion point needs content.");
    }
    if (draft.decisions.some((value) => !value.trim())) {
      return setError("Every decision needs content.");
    }
    if (draft.actionItems.some((item) => !item.description.trim())) {
      return setError("Every action item needs a description.");
    }

    const points = draft.discussionPoints.map((value) => value.trim());
    const decisions = draft.decisions.map((value) => value.trim());
    const actionItems = draft.actionItems
      .map((item) => ({
        description: item.description.trim(),
        ownerEmployeeId: item.ownerEmployeeId || null,
        dueDate: item.dueDate || null,
      }));
    const summary = draft.summary.trim();
    const notes = draft.additionalNotes.trim();

    if (
      !summary &&
      !notes &&
      !points.length &&
      !decisions.length &&
      !actionItems.length
    ) {
      return setError(
        "Add a summary, notes, or at least one discussion point, decision or action item.",
      );
    }

    setSaving(true);
    try {
      const saved = details
        ? await api.calendar.details.patch(entry.id, {
            rowVersion: details.rowVersion,
            summary: summary || null,
            additionalNotes: notes || null,
            discussionPoints: points.map((content) => ({ content })),
            decisions: decisions.map((content) => ({ content })),
            actionItems,
          })
        : await api.calendar.details.create(entry.id, {
            ...(summary ? { summary } : {}),
            ...(notes ? { additionalNotes: notes } : {}),
            ...(points.length
              ? { discussionPoints: points.map((content) => ({ content })) }
              : {}),
            ...(decisions.length
              ? { decisions: decisions.map((content) => ({ content })) }
              : {}),
            ...(actionItems.length ? { actionItems } : {}),
          });
      setDetails(saved);
      setDraft(null);
      setNotice("Meeting details saved.");
    } catch (caught) {
      setError(describeApiError(caught, "Meeting details could not be saved."));
      if (isStaleVersionError(caught)) {
        // Pick up the new rowVersion and content; the editor closes so nothing stale is resubmitted.
        setDraft(null);
        await load(true);
      }
    } finally {
      setSaving(false);
    }
  };

  const setList = (key: "discussionPoints" | "decisions", values: string[]) =>
    setDraft((current) => (current ? { ...current, [key]: values } : current));

  return (
    <section
      id={`meeting-details-${entry.id}`}
      className="scroll-mt-24 space-y-3 rounded-xl border border-asquare-border bg-asquare-panel p-4"
    >
      <div className="flex items-center justify-between">
        <h4 className="text-sm font-semibold text-primary">Meeting details</h4>
        {canEdit && !draft && loaded && (
          <button
            type="button"
            className={buttonClass}
            onClick={() => {
              setNotice(null);
              setDraft(details ? draftFrom(details) : emptyDraft());
            }}
          >
            {details ? "Edit details" : "Add details"}
          </button>
        )}
      </div>

      {error && <Notice tone="error">{error}</Notice>}
      {notice && <Notice tone="info">{notice}</Notice>}
      {!loaded && <p className="text-xs text-subtle">Loading...</p>}

      {loaded && !details && !draft && (
        <p className="text-xs text-subtle">
          No discussion points, decisions or action items recorded yet.
          {canEdit
            ? " Use Add details above to record them."
            : " Details can only be added by an authorized manager while the meeting is Scheduled."}
        </p>
      )}

      {details && !draft && (
        <div className="space-y-3 text-xs">
          {details.summary && (
            <Block title="Summary">
              <p className="whitespace-pre-wrap">{details.summary}</p>
            </Block>
          )}
          {details.discussionPoints.length > 0 && (
            <Block title="Discussion points">
              <ol className="list-decimal space-y-1 pl-4">
                {details.discussionPoints.map((point) => (
                  <li key={point.id}>{point.content}</li>
                ))}
              </ol>
            </Block>
          )}
          {details.decisions.length > 0 && (
            <Block title="Decisions">
              <ol className="list-decimal space-y-1 pl-4">
                {details.decisions.map((decision) => (
                  <li key={decision.id}>{decision.content}</li>
                ))}
              </ol>
            </Block>
          )}
          {details.actionItems.length > 0 && (
            <Block title="Action items">
              <ul className="space-y-1.5">
                {details.actionItems.map((item) => (
                  <li key={item.id}>
                    {item.description}
                    <span className="block text-subtle">
                      {item.ownerEmployeeId
                        ? `Owner ${nameOf(item.ownerEmployeeId)}`
                        : "No owner"}
                      {item.dueDate && ` - due ${formatDateOnly(item.dueDate)}`}
                    </span>
                  </li>
                ))}
              </ul>
            </Block>
          )}
          {details.additionalNotes && (
            <Block title="Additional notes">
              <p className="whitespace-pre-wrap">{details.additionalNotes}</p>
            </Block>
          )}
          <p className="text-subtle">
            Recorded by {nameOf(details.recordedByEmployeeId)} - updated{" "}
            {formatInstant(details.updatedAt)}
          </p>
        </div>
      )}

      {draft && (
        <div className="space-y-3 rounded-lg border border-asquare-border p-3 text-xs">
          <label className="block font-medium text-primary">
            Summary
            <textarea
              rows={2}
              maxLength={4000}
              value={draft.summary}
              onChange={(event) =>
                setDraft({ ...draft, summary: event.target.value })
              }
              className={inputClass}
            />
          </label>

          <StringList
            label="Discussion points"
            values={draft.discussionPoints}
            onChange={(values) => setList("discussionPoints", values)}
          />
          <StringList
            label="Decisions"
            values={draft.decisions}
            onChange={(values) => setList("decisions", values)}
          />

          <div className="space-y-2">
            <p className="font-medium text-primary">Action items</p>
            {draft.actionItems.map((item, index) => (
              <div
                key={index}
                className="grid gap-2 sm:grid-cols-[2fr_1fr_1fr_auto]"
              >
                <input
                  required
                  placeholder="What needs to happen"
                  maxLength={2000}
                  value={item.description}
                  onChange={(event) =>
                    setDraft({
                      ...draft,
                      actionItems: draft.actionItems.map((row, i) =>
                        i === index
                          ? { ...row, description: event.target.value }
                          : row,
                      ),
                    })
                  }
                  className="rounded border p-2 outline-none focus:border-asquare-primary"
                />
                <select
                  aria-label="Owner"
                  value={item.ownerEmployeeId}
                  onChange={(event) =>
                    setDraft({
                      ...draft,
                      actionItems: draft.actionItems.map((row, i) =>
                        i === index
                          ? { ...row, ownerEmployeeId: event.target.value }
                          : row,
                      ),
                    })
                  }
                  className="rounded border p-2 outline-none focus:border-asquare-primary"
                >
                  <option value="">No owner</option>
                  {people.map((person) => (
                    <option key={person.employeeId} value={person.employeeId}>
                      {person.displayName}
                    </option>
                  ))}
                </select>
                <input
                  type="date"
                  aria-label="Due date"
                  value={item.dueDate}
                  onChange={(event) =>
                    setDraft({
                      ...draft,
                      actionItems: draft.actionItems.map((row, i) =>
                        i === index
                          ? { ...row, dueDate: event.target.value }
                          : row,
                      ),
                    })
                  }
                  className="rounded border p-2 outline-none focus:border-asquare-primary"
                />
                <button
                  type="button"
                  aria-label="Remove action item"
                  onClick={() =>
                    setDraft({
                      ...draft,
                      actionItems: draft.actionItems.filter(
                        (_, i) => i !== index,
                      ),
                    })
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
                setDraft({
                  ...draft,
                  actionItems: [
                    ...draft.actionItems,
                    { description: "", ownerEmployeeId: "", dueDate: "" },
                  ],
                })
              }
              className="font-semibold text-asquare-accent"
            >
              + Add action item
            </button>
          </div>

          <label className="block font-medium text-primary">
            Additional notes
            <textarea
              rows={2}
              maxLength={4000}
              value={draft.additionalNotes}
              onChange={(event) =>
                setDraft({ ...draft, additionalNotes: event.target.value })
              }
              className={inputClass}
            />
          </label>

          <div className="flex justify-end gap-2">
            <button
              type="button"
              className={buttonClass}
              onClick={() => setDraft(null)}
            >
              Cancel
            </button>
            <button
              type="button"
              onClick={save}
              disabled={saving}
              className="rounded bg-asquare-primary px-3 py-1.5 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:opacity-60"
            >
              {saving ? "Saving..." : "Save details"}
            </button>
          </div>
        </div>
      )}
    </section>
  );
}

function Block({
  title,
  children,
}: {
  title: string;
  children: React.ReactNode;
}) {
  return (
    <div className="rounded-md bg-asquare-muted p-3">
      <p className="mb-1 font-semibold text-muted">{title}</p>
      <div className="text-primary">{children}</div>
    </div>
  );
}

function StringList({
  label,
  values,
  onChange,
}: {
  label: string;
  values: string[];
  onChange: (values: string[]) => void;
}) {
  return (
    <div className="space-y-2">
      <p className="font-medium text-primary">{label}</p>
      {values.map((value, index) => (
        <div key={index} className="flex gap-2">
          <input
            required
            maxLength={2000}
            value={value}
            onChange={(event) =>
              onChange(
                values.map((item, i) =>
                  i === index ? event.target.value : item,
                ),
              )
            }
            className="flex-1 rounded border p-2 outline-none focus:border-asquare-primary"
          />
          <button
            type="button"
            aria-label={`Remove ${label.toLowerCase()} item`}
            onClick={() => onChange(values.filter((_, i) => i !== index))}
            className="text-subtle hover:text-muted"
          >
            x
          </button>
        </div>
      ))}
      <button
        type="button"
        onClick={() => onChange([...values, ""])}
        className="font-semibold text-asquare-accent"
      >
        + Add
      </button>
    </div>
  );
}
