"use client";

import { useMemo, useState } from "react";
import { api, describeApiError, isStaleVersionError } from "@/shared/lib/api";
import type {
  ProfileListItem,
  TaskDetail,
  TaskPriority,
} from "@/shared/lib/api";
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
  "mt-1 w-full rounded border p-2 outline-none focus:border-asquare-primary";

/**
 * Create (no `task`) or edit (with `task`) form. Edit sends the TASK's rowVersion; assignees are only chosen on
 * create (existing assignments change through the assignment routes, not through PATCH).
 */
export function TaskFormModal({
  task,
  people,
  onClose,
  onSaved,
  onStale,
}: {
  task?: TaskDetail;
  people: ProfileListItem[];
  onClose: () => void;
  onSaved: (task: TaskDetail) => void;
  /** Called when the save hit a stale rowVersion, after which the caller reloads the task. */
  onStale?: () => Promise<void> | void;
}) {
  const [title, setTitle] = useState(task?.title ?? "");
  const [description, setDescription] = useState(task?.description ?? "");
  const [priority, setPriority] = useState<TaskPriority>(
    task?.priority ?? "Normal",
  );
  const [deadline, setDeadline] = useState(
    task ? instantToLocalInput(task.deadlineAt) : "",
  );
  const [timeZoneId, setTimeZoneId] = useState(
    task?.timeZoneId ?? localTimeZoneId(),
  );
  const [assigneeIds, setAssigneeIds] = useState<string[]>([]);
  const [assigneeSearch, setAssigneeSearch] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const visiblePeople = useMemo(() => {
    const needle = assigneeSearch.trim().toLowerCase();
    return needle
      ? people.filter((person) =>
          person.displayName.toLowerCase().includes(needle),
        )
      : people;
  }, [people, assigneeSearch]);

  const toggleAssignee = (id: string) =>
    setAssigneeIds((current) =>
      current.includes(id)
        ? current.filter((value) => value !== id)
        : [...current, id],
    );

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);
    if (!title.trim()) return setError("A title is required.");
    if (!deadline) return setError("A deadline is required.");
    if (!isIanaTimeZoneId(timeZoneId)) {
      return setError(
        "Enter a recognized IANA time zone, such as Asia/Amman or Etc/UTC.",
      );
    }
    if (!task && assigneeIds.length === 0) {
      return setError("Choose at least one assignee.");
    }

    setSaving(true);
    try {
      const deadlineAt = localInputToInstant(deadline);
      const saved = task
        ? await api.tasks.update(task.id, {
            rowVersion: task.rowVersion,
            title,
            description,
            priority,
            deadlineAt,
            timeZoneId: timeZoneId.trim(),
          })
        : await api.tasks.create({
            title,
            description,
            priority,
            deadlineAt,
            timeZoneId: timeZoneId.trim(),
            assigneeEmployeeIds: assigneeIds,
          });
      onSaved(saved);
    } catch (caught) {
      setError(describeApiError(caught, "The task could not be saved."));
      if (isStaleVersionError(caught)) {
        await onStale?.();
      }
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal title={task ? "Edit task" : "New task"} onClose={onClose}>
      <form onSubmit={submit} className="mt-4 space-y-3 text-xs">
        {error && <Notice tone="error">{error}</Notice>}
        <label className="block font-medium text-primary">
          Title
          <input
            required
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
              onChange={(event) =>
                setPriority(event.target.value as TaskPriority)
              }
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

        {!task && (
          <fieldset className="rounded border p-3">
            <legend className="px-1 font-medium text-primary">
              Assignees ({assigneeIds.length} selected)
            </legend>
            <input
              placeholder="Search people"
              value={assigneeSearch}
              onChange={(event) => setAssigneeSearch(event.target.value)}
              className="mb-2 w-full rounded border p-2 outline-none focus:border-asquare-primary"
            />
            <div className="max-h-40 space-y-1 overflow-y-auto">
              {visiblePeople.length === 0 && (
                <p className="text-subtle">No matching people.</p>
              )}
              {visiblePeople.map((person) => (
                <label
                  key={person.employeeId}
                  className="flex cursor-pointer items-center gap-2 rounded px-1 py-0.5 hover:bg-asquare-primary/10"
                >
                  <input
                    type="checkbox"
                    checked={assigneeIds.includes(person.employeeId)}
                    onChange={() => toggleAssignee(person.employeeId)}
                  />
                  <span>{person.displayName}</span>
                  {person.department && (
                    <span className="text-subtle">
                      {person.department.displayName}
                    </span>
                  )}
                </label>
              ))}
            </div>
          </fieldset>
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
            {saving ? "Saving..." : task ? "Save changes" : "Create task"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
