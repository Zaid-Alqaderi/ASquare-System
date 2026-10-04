"use client";

import { useCallback, useEffect, useState, type ReactNode } from "react";
import { api, describeApiError } from "@/shared/lib/api";
import type {
  CalendarEntryDetail,
  MeetingActionItem,
  MeetingActionItemAddInput,
  MeetingDetails,
  ProfileListItem,
} from "@/shared/lib/api";
import { Notice } from "@/shared/components/data-panels/Notice";
import {
  formatDateOnly,
  formatInstant,
} from "@/shared/components/data-panels/format";

const inputClass =
  "mt-1 w-full rounded border p-2 text-xs outline-none focus:border-asquare-primary";
const buttonClass =
  "shrink-0 rounded border border-asquare-input px-3 py-1.5 text-xs font-semibold text-primary hover:bg-asquare-primary/10 disabled:opacity-50";

/**
 * Meeting details (notes, discussion points, decisions, action items) are an append-only sub-resource of the
 * calendar entry at /calendar/{id}/details/*: every participant's contribution is a separate, attributed row
 * that is kept forever - nobody's addition overwrites anyone else's.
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
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      setDetails(await api.calendar.details.get(entry.id));
      setError(null);
    } catch (caught) {
      setError(
        describeApiError(caught, "Meeting details could not be loaded."),
      );
    } finally {
      setLoaded(true);
    }
  }, [entry.id]);

  useEffect(() => {
    void load();
  }, [load]);

  const canAdd = canManage && entry.status === "Scheduled";
  const itemCount = details
    ? details.notes.length +
      details.discussionPoints.length +
      details.decisions.length +
      details.actionItems.length
    : 0;

  return (
    <section
      id={`meeting-details-${entry.id}`}
      className="scroll-mt-24 space-y-4 rounded-xl border border-asquare-border bg-asquare-panel p-4"
    >
      <div>
        <h4 className="text-sm font-semibold text-primary">
          Meeting details
        </h4>
        <p className="mt-0.5 text-xs text-muted">
          {loaded
            ? `${itemCount} item${itemCount === 1 ? "" : "s"} from the meeting's participants`
            : "Loading..."}
        </p>
      </div>

      {error && <Notice tone="error">{error}</Notice>}

      {loaded && (
        <div className="space-y-4">
          <DetailList
            title="Notes"
            items={details?.notes ?? []}
            maxLength={4000}
            placeholder="Add a note"
            renderContent={(item) => item.content}
            nameOf={nameOf}
            canAdd={canAdd}
            onAdd={async (content) => {
              setDetails(await api.calendar.details.addNote(entry.id, content));
            }}
          />
          <DetailList
            title="Discussion points"
            items={details?.discussionPoints ?? []}
            maxLength={2000}
            placeholder="Add a discussion point"
            renderContent={(item) => item.content}
            nameOf={nameOf}
            canAdd={canAdd}
            onAdd={async (content) => {
              setDetails(
                await api.calendar.details.addDiscussionPoint(
                  entry.id,
                  content,
                ),
              );
            }}
          />
          <DetailList
            title="Decisions"
            items={details?.decisions ?? []}
            maxLength={2000}
            placeholder="Add a decision"
            renderContent={(item) => item.content}
            nameOf={nameOf}
            canAdd={canAdd}
            onAdd={async (content) => {
              setDetails(
                await api.calendar.details.addDecision(entry.id, content),
              );
            }}
          />
          <ActionItemList
            items={details?.actionItems ?? []}
            people={people}
            nameOf={nameOf}
            canAdd={canAdd}
            onAdd={async (input) => {
              setDetails(
                await api.calendar.details.addActionItem(entry.id, input),
              );
            }}
          />

          {itemCount === 0 && !canAdd && (
            <p className="text-xs text-subtle">
              Nothing recorded yet.
              {entry.status === "Scheduled"
                ? " Only the meeting's participants can add notes, discussion points, decisions or action items."
                : " Details can only be added while the meeting is Scheduled."}
            </p>
          )}
        </div>
      )}
    </section>
  );
}

function SectionShell({
  title,
  count,
  children,
}: {
  title: string;
  count: number;
  children: ReactNode;
}) {
  return (
    <div className="space-y-2 rounded-lg border border-asquare-border/60 p-3">
      <h5 className="text-xs font-semibold uppercase tracking-wide text-muted">
        {title} ({count})
      </h5>
      {children}
    </div>
  );
}

function AuthorLine({
  nameOf,
  authorEmployeeId,
  createdAt,
}: {
  nameOf: (employeeId: string | null | undefined) => string;
  authorEmployeeId: string;
  createdAt: string;
}) {
  return (
    <p className="mt-1 text-subtle">
      {nameOf(authorEmployeeId)} &middot; {formatInstant(createdAt)}
    </p>
  );
}

function DetailList<
  T extends { id: string; authorEmployeeId: string; createdAt: string },
>({
  title,
  items,
  maxLength,
  placeholder,
  renderContent,
  nameOf,
  canAdd,
  onAdd,
}: {
  title: string;
  items: T[];
  maxLength: number;
  placeholder: string;
  renderContent: (item: T) => string;
  nameOf: (employeeId: string | null | undefined) => string;
  canAdd: boolean;
  onAdd: (content: string) => Promise<void>;
}) {
  const [draft, setDraft] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async () => {
    const content = draft.trim();
    if (!content) return;
    setSaving(true);
    setError(null);
    try {
      await onAdd(content);
      setDraft("");
    } catch (caught) {
      setError(describeApiError(caught, "That could not be added."));
    } finally {
      setSaving(false);
    }
  };

  return (
    <SectionShell title={title} count={items.length}>
      {items.length > 0 ? (
        <ul className="space-y-1.5">
          {items.map((item) => (
            <li
              key={item.id}
              className="rounded-md bg-asquare-muted p-2.5 text-xs"
            >
              <p className="whitespace-pre-wrap text-primary">
                {renderContent(item)}
              </p>
              <AuthorLine
                nameOf={nameOf}
                authorEmployeeId={item.authorEmployeeId}
                createdAt={item.createdAt}
              />
            </li>
          ))}
        </ul>
      ) : (
        <p className="text-xs text-subtle">Nothing yet.</p>
      )}
      {error && <Notice tone="error">{error}</Notice>}
      {canAdd && (
        <div className="flex gap-2">
          <input
            value={draft}
            maxLength={maxLength}
            placeholder={placeholder}
            onChange={(event) => setDraft(event.target.value)}
            onKeyDown={(event) => {
              if (event.key === "Enter") void submit();
            }}
            className={inputClass}
          />
          <button
            type="button"
            disabled={saving || !draft.trim()}
            onClick={() => void submit()}
            className={buttonClass}
          >
            {saving ? "Adding..." : "Add"}
          </button>
        </div>
      )}
    </SectionShell>
  );
}

function ActionItemList({
  items,
  people,
  nameOf,
  canAdd,
  onAdd,
}: {
  items: MeetingActionItem[];
  people: ProfileListItem[];
  nameOf: (employeeId: string | null | undefined) => string;
  canAdd: boolean;
  onAdd: (input: MeetingActionItemAddInput) => Promise<void>;
}) {
  const [description, setDescription] = useState("");
  const [ownerEmployeeId, setOwnerEmployeeId] = useState("");
  const [dueDate, setDueDate] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async () => {
    const trimmed = description.trim();
    if (!trimmed) return;
    setSaving(true);
    setError(null);
    try {
      await onAdd({
        description: trimmed,
        ownerEmployeeId: ownerEmployeeId || null,
        dueDate: dueDate || null,
      });
      setDescription("");
      setOwnerEmployeeId("");
      setDueDate("");
    } catch (caught) {
      setError(describeApiError(caught, "That action item could not be added."));
    } finally {
      setSaving(false);
    }
  };

  return (
    <SectionShell title="Action items" count={items.length}>
      {items.length > 0 ? (
        <ul className="space-y-1.5">
          {items.map((item) => (
            <li
              key={item.id}
              className="rounded-md bg-asquare-muted p-2.5 text-xs"
            >
              <p className="text-primary">{item.description}</p>
              <p className="mt-1 text-subtle">
                {item.ownerEmployeeId
                  ? `Owner ${nameOf(item.ownerEmployeeId)}`
                  : "No owner"}
                {item.dueDate && ` · due ${formatDateOnly(item.dueDate)}`}
              </p>
              <AuthorLine
                nameOf={nameOf}
                authorEmployeeId={item.authorEmployeeId}
                createdAt={item.createdAt}
              />
            </li>
          ))}
        </ul>
      ) : (
        <p className="text-xs text-subtle">Nothing yet.</p>
      )}
      {error && <Notice tone="error">{error}</Notice>}
      {canAdd && (
        <div className="grid gap-2 sm:grid-cols-[2fr_1fr_1fr_auto]">
          <input
            placeholder="What needs to happen"
            maxLength={2000}
            value={description}
            onChange={(event) => setDescription(event.target.value)}
            className={inputClass}
          />
          <select
            aria-label="Owner"
            value={ownerEmployeeId}
            onChange={(event) => setOwnerEmployeeId(event.target.value)}
            className={inputClass}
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
            value={dueDate}
            onChange={(event) => setDueDate(event.target.value)}
            className={inputClass}
          />
          <button
            type="button"
            disabled={saving || !description.trim()}
            onClick={() => void submit()}
            className={buttonClass}
          >
            {saving ? "Adding..." : "Add"}
          </button>
        </div>
      )}
    </SectionShell>
  );
}
