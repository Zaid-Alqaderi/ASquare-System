"use client";

import { useState } from "react";
import { describeApiError } from "@/shared/lib/api";
import type { ProfileListItem, TaskDetail, TaskPriority } from "@/shared/lib/api";
import { TASK_PRIORITIES } from "@/shared/lib/api/types/tasks.types";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import { PeoplePicker } from "@/shared/components/data-panels/PeoplePicker";
import {
  instantToLocalInput,
  isIanaTimeZoneId,
  localInputToInstant,
  localTimeZoneId,
} from "@/shared/components/data-panels/format";
import { useLeaveUnavailableIds } from "@/shared/hooks/useLeaveAvailability";

const inputClass =
  "mt-1 w-full rounded-lg border border-asquare-input bg-asquare-panel p-2 text-xs text-primary outline-none focus:border-asquare-primary";

function defaultDeadline(): string {
  return instantToLocalInput(new Date(Date.now() + 7 * 86_400_000).toISOString());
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
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const unavailableIds = useLeaveUnavailableIds(
    people.map((person) => person.employeeId),
    deadline ? deadline.slice(0, 10) : null,
  );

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
      <form onSubmit={submit} className="mt-4 text-xs">
        {error && (
          <div className="mb-3">
            <Notice tone="error">{error}</Notice>
          </div>
        )}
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

          <PeoplePicker
            people={people}
            selectedIds={assigneeIds}
            onChange={setAssigneeIds}
            excludeIds={unavailableIds}
            label="Assigned to"
          />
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
    </Modal>
  );
}
