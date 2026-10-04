"use client";

import { useMemo, useState } from "react";
import {
  DndContext,
  DragOverlay,
  PointerSensor,
  useDraggable,
  useDroppable,
  useSensor,
  useSensors,
  type DragEndEvent,
  type DragStartEvent,
} from "@dnd-kit/core";
import { CSS } from "@dnd-kit/utilities";
import { FiCheck, FiSearch, FiX } from "react-icons/fi";
import { describeApiError } from "@/shared/lib/api";
import type { ProfileListItem, TaskDetail, TaskPriority } from "@/shared/lib/api";
import { TASK_PRIORITIES } from "@/shared/lib/api/types/tasks.types";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import {
  instantToLocalInput,
  isIanaTimeZoneId,
  localInputToInstant,
  localTimeZoneId,
} from "@/shared/components/data-panels/format";

const inputClass =
  "mt-1 w-full rounded-lg border border-asquare-input bg-asquare-panel p-2 text-xs text-primary outline-none focus:border-asquare-primary";

const DROP_ZONE_ID = "board-task-create-assignee-tray";
const dragIdOf = (employeeId: string) => `board-task-create-person:${employeeId}`;

function initialsOf(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return "?";
  const first = parts[0]?.[0] ?? "";
  const last = parts.length > 1 ? parts[parts.length - 1]?.[0] ?? "" : "";
  return (first + last).toUpperCase();
}

function defaultDeadline(): string {
  return instantToLocalInput(new Date(Date.now() + 7 * 86_400_000).toISOString());
}

function PersonAvatar({ name }: { name: string }) {
  return (
    <span className="flex h-7 w-7 shrink-0 items-center justify-center rounded-full bg-asquare-primary/15 text-[10px] font-semibold text-asquare-primary">
      {initialsOf(name)}
    </span>
  );
}

/** Draggable + clickable row in the assignee sidebar. Dragging it onto the tray or clicking it both assign. */
function AssigneeRow({
  person,
  selected,
  onToggle,
}: {
  person: ProfileListItem;
  selected: boolean;
  onToggle: () => void;
}) {
  const { attributes, listeners, setNodeRef, transform, isDragging } = useDraggable({
    id: dragIdOf(person.employeeId),
    data: { employeeId: person.employeeId, displayName: person.displayName },
  });

  return (
    <button
      ref={setNodeRef}
      type="button"
      onClick={onToggle}
      {...listeners}
      {...attributes}
      style={{ transform: CSS.Translate.toString(transform) }}
      className={`flex w-full cursor-grab items-center gap-2 rounded-lg px-2 py-1.5 text-left text-xs transition-colors duration-150 active:cursor-grabbing ${
        isDragging ? "opacity-30" : ""
      } ${
        selected
          ? "bg-asquare-primary/10 text-primary"
          : "text-muted hover:bg-asquare-primary/5 hover:text-primary"
      }`}
    >
      <PersonAvatar name={person.displayName} />
      <span className="min-w-0 flex-1">
        <span className="block truncate font-medium">{person.displayName}</span>
        {person.department && (
          <span className="block truncate text-[10px] text-subtle">
            {person.department.displayName}
          </span>
        )}
      </span>
      {selected && <FiCheck aria-hidden className="shrink-0 text-asquare-primary" />}
    </button>
  );
}

/** The drop target for dragged rows, and the visible list of who is currently assigned. */
function AssignedTray({
  people,
  onRemove,
}: {
  people: ProfileListItem[];
  onRemove: (employeeId: string) => void;
}) {
  const { setNodeRef, isOver } = useDroppable({ id: DROP_ZONE_ID });

  return (
    <div
      ref={setNodeRef}
      className={`flex min-h-16 flex-wrap items-start gap-1.5 rounded-lg border-2 border-dashed p-2 transition-colors duration-150 ${
        isOver ? "border-asquare-primary bg-asquare-primary/5" : "border-asquare-border"
      }`}
    >
      {people.length === 0 ? (
        <p className="px-1 py-1 text-[11px] text-subtle">
          Click a name on the right, or drag it here, to assign it.
        </p>
      ) : (
        people.map((person) => (
          <span
            key={person.employeeId}
            className="flex items-center gap-1.5 rounded-full bg-asquare-primary/10 px-2 py-1 text-[11px] font-medium text-primary"
          >
            {person.displayName}
            <button
              type="button"
              onClick={() => onRemove(person.employeeId)}
              aria-label={`Remove ${person.displayName}`}
              className="cursor-pointer text-subtle hover:text-asquare-destructive"
            >
              <FiX aria-hidden size={12} />
            </button>
          </span>
        ))
      )}
    </div>
  );
}

/**
 * Full task-detail modal used by the board's per-column "+ Add task" shortcut. Unlike the old inline,
 * title-only quick-add (which silently defaulted priority/deadline/timezone and self-assigned the
 * caller), this collects every field up front - the column/project placement is the only thing implied by
 * context (shown as a static label, not a picker), since that's exactly what the caller already decided by
 * clicking "+" on that column.
 */
export function BoardTaskCreateModal({
  columnName,
  people,
  myEmployeeId,
  onClose,
  onCreate,
}: {
  columnName: string;
  people: ProfileListItem[];
  myEmployeeId: string | null;
  onClose: () => void;
  onCreate: (input: {
    title: string;
    description: string;
    priority: TaskPriority;
    deadlineAt: string;
    timeZoneId: string;
    assigneeEmployeeIds: string[];
  }) => Promise<TaskDetail>;
}) {
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [priority, setPriority] = useState<TaskPriority>("Normal");
  const [deadline, setDeadline] = useState(defaultDeadline);
  const [timeZoneId, setTimeZoneId] = useState(localTimeZoneId);
  const [assigneeIds, setAssigneeIds] = useState<string[]>(
    myEmployeeId ? [myEmployeeId] : [],
  );
  const [assigneeSearch, setAssigneeSearch] = useState("");
  const [draggingName, setDraggingName] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 4 } }));

  const peopleById = useMemo(
    () => new Map(people.map((person) => [person.employeeId, person])),
    [people],
  );
  const selectedPeople = useMemo(
    () => assigneeIds.map((id) => peopleById.get(id)).filter((p): p is ProfileListItem => p != null),
    [assigneeIds, peopleById],
  );
  const visiblePeople = useMemo(() => {
    const needle = assigneeSearch.trim().toLowerCase();
    return needle
      ? people.filter((person) => person.displayName.toLowerCase().includes(needle))
      : people;
  }, [people, assigneeSearch]);

  const addAssignee = (employeeId: string) =>
    setAssigneeIds((current) => (current.includes(employeeId) ? current : [...current, employeeId]));
  const toggleAssignee = (employeeId: string) =>
    setAssigneeIds((current) =>
      current.includes(employeeId)
        ? current.filter((value) => value !== employeeId)
        : [...current, employeeId],
    );

  const onDragStart = ({ active }: DragStartEvent) => {
    setDraggingName((active.data.current as { displayName?: string } | undefined)?.displayName ?? null);
  };
  const onDragEnd = ({ active, over }: DragEndEvent) => {
    setDraggingName(null);
    if (over?.id !== DROP_ZONE_ID) return;
    const employeeId = (active.data.current as { employeeId?: string } | undefined)?.employeeId;
    if (employeeId) addAssignee(employeeId);
  };

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);
    if (!title.trim()) return setError("A title is required.");
    if (!deadline) return setError("A deadline is required.");
    if (!isIanaTimeZoneId(timeZoneId)) {
      return setError("Enter a recognized IANA time zone, such as Asia/Amman or Etc/UTC.");
    }
    if (assigneeIds.length === 0) {
      return setError("Choose at least one assignee.");
    }

    setSaving(true);
    try {
      await onCreate({
        title,
        description,
        priority,
        deadlineAt: localInputToInstant(deadline),
        timeZoneId: timeZoneId.trim(),
        assigneeEmployeeIds: assigneeIds,
      });
      onClose();
    } catch (caught) {
      setError(describeApiError(caught, "The task could not be created."));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal title={`New task · ${columnName}`} onClose={onClose} wide>
      <DndContext sensors={sensors} onDragStart={onDragStart} onDragEnd={onDragEnd} onDragCancel={() => setDraggingName(null)}>
        <form onSubmit={submit} className="mt-4 text-xs">
          {error && (
            <div className="mb-3">
              <Notice tone="error">{error}</Notice>
            </div>
          )}
          <div className="grid gap-4 md:grid-cols-[1fr_15rem]">
            <div className="space-y-3">
              <label className="block font-medium text-primary">
                Title
                <input
                  required
                  autoFocus
                  maxLength={255}
                  value={title}
                  onChange={(event) => setTitle(event.target.value)}
                  className={inputClass}
                />
              </label>
              <label className="block font-medium text-primary">
                Description
                <textarea
                  rows={3}
                  maxLength={4000}
                  value={description}
                  onChange={(event) => setDescription(event.target.value)}
                  className={inputClass}
                />
              </label>
              <div className="grid grid-cols-2 gap-3">
                <label className="font-medium text-primary">
                  Priority
                  <select
                    required
                    value={priority}
                    onChange={(event) => setPriority(event.target.value as TaskPriority)}
                    className={inputClass}
                  >
                    {TASK_PRIORITIES.map((value) => (
                      <option key={value}>{value}</option>
                    ))}
                  </select>
                </label>
                <label className="font-medium text-primary">
                  Deadline (your local time)
                  <input
                    required
                    type="datetime-local"
                    value={deadline}
                    onChange={(event) => setDeadline(event.target.value)}
                    className={inputClass}
                  />
                </label>
              </div>
              <label className="block font-medium text-primary">
                Time zone (IANA id)
                <input
                  required
                  maxLength={128}
                  value={timeZoneId}
                  onChange={(event) => setTimeZoneId(event.target.value)}
                  className={inputClass}
                />
              </label>

              <div>
                <p className="font-medium text-primary">
                  Assigned to ({assigneeIds.length})
                </p>
                <div className="mt-1">
                  <AssignedTray people={selectedPeople} onRemove={(id) => toggleAssignee(id)} />
                </div>
              </div>
            </div>

            <div className="flex min-h-0 flex-col rounded-lg border border-asquare-border bg-asquare-muted/20 p-2">
              <p className="px-1 pb-1.5 text-[11px] font-semibold uppercase tracking-wide text-subtle">
                People
              </p>
              <div className="relative mb-2">
                <FiSearch aria-hidden className="pointer-events-none absolute left-2 top-1/2 -translate-y-1/2 text-subtle" />
                <input
                  placeholder="Search people"
                  value={assigneeSearch}
                  onChange={(event) => setAssigneeSearch(event.target.value)}
                  className="w-full rounded-lg border border-asquare-input bg-asquare-panel py-1.5 pl-7 pr-2 text-xs text-primary outline-none focus:border-asquare-primary"
                />
              </div>
              <div className="max-h-64 flex-1 space-y-0.5 overflow-y-auto md:max-h-80">
                {visiblePeople.length === 0 ? (
                  <p className="px-1 py-2 text-subtle">No matching people.</p>
                ) : (
                  visiblePeople.map((person) => (
                    <AssigneeRow
                      key={person.employeeId}
                      person={person}
                      selected={assigneeIds.includes(person.employeeId)}
                      onToggle={() => toggleAssignee(person.employeeId)}
                    />
                  ))
                )}
              </div>
            </div>
          </div>

          <div className="flex justify-end gap-2 pt-4">
            <button
              type="button"
              onClick={onClose}
              className="cursor-pointer rounded-lg border border-asquare-input px-4 py-2 font-medium text-muted hover:bg-asquare-primary/10"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={saving}
              className="cursor-pointer rounded-lg bg-asquare-primary px-4 py-2 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:cursor-not-allowed disabled:opacity-60"
            >
              {saving ? "Creating..." : "Create task"}
            </button>
          </div>
        </form>

        <DragOverlay>
          {draggingName ? (
            <span className="flex items-center gap-1.5 rounded-full border border-asquare-border-strong bg-asquare-panel px-2.5 py-1.5 text-[11px] font-medium text-primary shadow-lg">
              <PersonAvatar name={draggingName} />
              {draggingName}
            </span>
          ) : null}
        </DragOverlay>
      </DndContext>
    </Modal>
  );
}
