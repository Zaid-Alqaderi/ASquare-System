"use client";

import { useId, useMemo, useState } from "react";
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
import { Avatar } from "@/shared/components/ui";
import type { ProfileGender } from "@/shared/lib/api";

export interface PeoplePickerPerson {
  employeeId: string;
  displayName: string;
  department?: { displayName: string } | null;
  gender?: ProfileGender | null;
}

/** Draggable + clickable row in the people sidebar. Dragging it onto the tray or clicking it both pick it. */
function PersonRow({
  person,
  dragId,
  selected,
  onToggle,
}: {
  person: PeoplePickerPerson;
  dragId: string;
  selected: boolean;
  onToggle: () => void;
}) {
  const { attributes, listeners, setNodeRef, transform, isDragging } = useDraggable({
    id: dragId,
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
      <Avatar name={person.displayName} employeeId={person.employeeId} gender={person.gender} size="sm" />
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

/** The drop target for dragged rows, and the visible list of who is currently picked. */
function PickedTray({
  dropZoneId,
  people,
  emptyHint,
  onRemove,
}: {
  dropZoneId: string;
  people: PeoplePickerPerson[];
  emptyHint: string;
  onRemove: (employeeId: string) => void;
}) {
  const { setNodeRef, isOver } = useDroppable({ id: dropZoneId });

  return (
    <div
      ref={setNodeRef}
      className={`flex min-h-16 flex-wrap items-start gap-1.5 rounded-lg border-2 border-dashed p-2 transition-colors duration-150 ${
        isOver ? "border-asquare-primary bg-asquare-primary/5" : "border-asquare-border"
      }`}
    >
      {people.length === 0 ? (
        <p className="px-1 py-1 text-[11px] text-subtle">{emptyHint}</p>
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
 * The reusable "add people" control: a searchable list on the right that a caller drags onto the tray, or just
 * clicks, to pick someone; the tray on the left shows who is picked so far with a one-click remove. Used by every
 * modal that assigns or invites people (task assignees, calendar attendees, project/committee members, ...) so the
 * interaction is identical everywhere.
 */
export function PeoplePicker({
  people,
  selectedIds,
  onChange,
  excludeIds,
  label = "Assigned",
  searchPlaceholder = "Search people",
  emptyHint = "Click a name on the right, or drag it here, to assign it.",
  listClassName = "max-h-64 md:max-h-80",
}: {
  people: PeoplePickerPerson[];
  selectedIds: string[];
  onChange: (ids: string[]) => void;
  /** People to hide from the right-hand list entirely (e.g. the caller, already added elsewhere). */
  excludeIds?: string[];
  label?: string;
  searchPlaceholder?: string;
  emptyHint?: string;
  listClassName?: string;
}) {
  const dropZoneId = useId();
  const [search, setSearch] = useState("");
  const [draggingName, setDraggingName] = useState<string | null>(null);
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 4 } }));

  const peopleById = useMemo(
    () => new Map(people.map((person) => [person.employeeId, person])),
    [people],
  );
  const selectedPeople = useMemo(
    () => selectedIds.map((id) => peopleById.get(id)).filter((p): p is PeoplePickerPerson => p != null),
    [selectedIds, peopleById],
  );
  const excluded = useMemo(() => new Set(excludeIds ?? []), [excludeIds]);
  const visiblePeople = useMemo(() => {
    const needle = search.trim().toLowerCase();
    return people.filter((person) => {
      if (excluded.has(person.employeeId)) return false;
      return !needle || person.displayName.toLowerCase().includes(needle);
    });
  }, [people, search, excluded]);

  const add = (employeeId: string) =>
    onChange(selectedIds.includes(employeeId) ? selectedIds : [...selectedIds, employeeId]);
  const toggle = (employeeId: string) =>
    onChange(
      selectedIds.includes(employeeId)
        ? selectedIds.filter((value) => value !== employeeId)
        : [...selectedIds, employeeId],
    );

  const dragIdOf = (employeeId: string) => `${dropZoneId}:${employeeId}`;

  const onDragStart = ({ active }: DragStartEvent) => {
    setDraggingName((active.data.current as { displayName?: string } | undefined)?.displayName ?? null);
  };
  const onDragEnd = ({ active, over }: DragEndEvent) => {
    setDraggingName(null);
    if (over?.id !== dropZoneId) return;
    const employeeId = (active.data.current as { employeeId?: string } | undefined)?.employeeId;
    if (employeeId) add(employeeId);
  };

  return (
    <DndContext sensors={sensors} onDragStart={onDragStart} onDragEnd={onDragEnd} onDragCancel={() => setDraggingName(null)}>
      <div className="grid gap-3 md:grid-cols-[1fr_15rem]">
        <div>
          <p className="font-medium text-primary">
            {label} ({selectedIds.length})
          </p>
          <div className="mt-1">
            <PickedTray
              dropZoneId={dropZoneId}
              people={selectedPeople}
              emptyHint={emptyHint}
              onRemove={(id) => toggle(id)}
            />
          </div>
        </div>

        <div className="flex min-h-0 flex-col rounded-lg border border-asquare-border bg-asquare-muted/20 p-2">
          <p className="px-1 pb-1.5 text-[11px] font-semibold uppercase tracking-wide text-subtle">
            People
          </p>
          <div className="relative mb-2">
            <FiSearch aria-hidden className="pointer-events-none absolute left-2 top-1/2 -translate-y-1/2 text-subtle" />
            <input
              placeholder={searchPlaceholder}
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              className="w-full rounded-lg border border-asquare-input bg-asquare-panel py-1.5 pl-7 pr-2 text-xs text-primary outline-none focus:border-asquare-primary"
            />
          </div>
          <div className={`flex-1 space-y-0.5 overflow-y-auto ${listClassName}`}>
            {visiblePeople.length === 0 ? (
              <p className="px-1 py-2 text-subtle">No matching people.</p>
            ) : (
              visiblePeople.map((person) => (
                <PersonRow
                  key={person.employeeId}
                  person={person}
                  dragId={dragIdOf(person.employeeId)}
                  selected={selectedIds.includes(person.employeeId)}
                  onToggle={() => toggle(person.employeeId)}
                />
              ))
            )}
          </div>
        </div>
      </div>

      <DragOverlay>
        {draggingName ? (
          <span className="flex items-center gap-1.5 rounded-full border border-asquare-border-strong bg-asquare-panel px-2.5 py-1.5 text-[11px] font-medium text-primary shadow-lg">
            {draggingName}
          </span>
        ) : null}
      </DragOverlay>
    </DndContext>
  );
}
