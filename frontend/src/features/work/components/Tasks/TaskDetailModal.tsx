"use client";

import { useState } from "react";
import { Badge } from "@/shared/components/ui";
import { api, describeApiError, isStaleVersionError } from "@/shared/lib/api";
import type {
  ProfileListItem,
  TaskAssignment,
  TaskDetail,
} from "@/shared/lib/api";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import { formatInstant, humanize } from "@/shared/components/data-panels/format";
import { TaskFormModal } from "./TaskFormModal";
import {
  assignmentTone,
  canArchiveTask,
  isAssignmentTerminal,
  isTaskClosed,
  priorityTone,
  sortAssignments,
  timelineTone,
  workflowTone,
} from "./tasks.utils";

const buttonClass =
  "rounded border px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-50";
const primaryButtonClass =
  "rounded bg-brand-700 px-3 py-1.5 text-xs font-semibold text-white hover:bg-brand-600 disabled:opacity-50";

export function TaskDetailModal({
  initial,
  people,
  nameOf,
  myEmployeeId,
  onClose,
  onChanged,
}: {
  initial: TaskDetail;
  people: ProfileListItem[];
  nameOf: (employeeId: string | null | undefined) => string;
  myEmployeeId: string | null;
  onClose: () => void;
  /** Called with every fresh copy of the task so the list behind the modal stays current. */
  onChanged: (task: TaskDetail) => void;
}) {
  const [task, setTask] = useState(initial);
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [editing, setEditing] = useState(false);
  const [rejecting, setRejecting] = useState<string | null>(null);
  const [rejectReason, setRejectReason] = useState("");
  const [replacing, setReplacing] = useState<string | null>(null);
  const [replacementId, setReplacementId] = useState("");

  const accept = (updated: TaskDetail) => {
    setTask(updated);
    onChanged(updated);
  };

  /** Re-fetches the task so the next mutation carries fresh task AND assignment rowVersions. */
  const reload = async () => {
    try {
      const fresh = await api.tasks.byId(task.id);
      if (fresh) accept(fresh);
    } catch {
      /* the original error message stays on screen */
    }
  };

  const run = async (key: string, action: () => Promise<TaskDetail>) => {
    setBusy(key);
    setError(null);
    try {
      accept(await action());
      setRejecting(null);
      setReplacing(null);
    } catch (caught) {
      setError(describeApiError(caught, "That action failed."));
      if (isStaleVersionError(caught)) {
        await reload();
      }
    } finally {
      setBusy(null);
    }
  };

  const closed = isTaskClosed(task);
  const assignments = sortAssignments(task.assignments);

  return (
    <>
      <Modal
        wide
        onClose={onClose}
        title={
          <span className="flex flex-wrap items-center gap-2">
            {task.title}
            <Badge tone={workflowTone[task.workflowStatus]}>
              {humanize(task.workflowStatus)}
            </Badge>
            <Badge tone={timelineTone[task.timelineStatus]}>
              {humanize(task.timelineStatus)}
            </Badge>
            {task.archivedAt && <Badge tone="slate">Archived</Badge>}
          </span>
        }
      >
        <div className="mt-4 space-y-5 text-xs">
          {error && <Notice tone="error">{error}</Notice>}

          <div className="grid gap-3 sm:grid-cols-3">
            <Field label="Priority">
              <Badge tone={priorityTone[task.priority]}>{task.priority}</Badge>
            </Field>
            <Field label={`Deadline (${task.timeZoneId})`}>
              {formatInstant(task.deadlineAt, task.timeZoneId)}
            </Field>
            <Field label="Created by">{nameOf(task.createdByEmployeeId)}</Field>
          </div>
          {task.description && (
            <p className="whitespace-pre-wrap rounded-md bg-slate-50 p-3 text-slate-700">
              {task.description}
            </p>
          )}
          {task.cancelledAt && (
            <p className="text-slate-500">
              Cancelled {formatInstant(task.cancelledAt)} by{" "}
              {nameOf(task.cancelledByEmployeeId)}
            </p>
          )}
          {task.archivedAt && (
            <p className="text-slate-500">
              Archived {formatInstant(task.archivedAt)} by{" "}
              {nameOf(task.archivedByEmployeeId)}
            </p>
          )}

          {/* Task-level actions: these send the TASK's rowVersion. */}
          <div className="flex flex-wrap gap-2 border-y py-3">
            {!closed && (
              <button type="button" className={buttonClass} onClick={() => setEditing(true)}>
                Edit
              </button>
            )}
            {!closed && (
              <button
                type="button"
                className={buttonClass}
                disabled={busy !== null}
                onClick={() => {
                  if (window.confirm("Cancel this task? Active assignments are closed.")) {
                    run("cancel", () =>
                      api.tasks.cancel(task.id, { rowVersion: task.rowVersion }),
                    );
                  }
                }}
              >
                {busy === "cancel" ? "Cancelling..." : "Cancel task"}
              </button>
            )}
            {canArchiveTask(task) && (
              <button
                type="button"
                className={buttonClass}
                disabled={busy !== null}
                onClick={() =>
                  run("archive", () =>
                    api.tasks.archive(task.id, { rowVersion: task.rowVersion }),
                  )
                }
              >
                {busy === "archive" ? "Archiving..." : "Archive"}
              </button>
            )}
            {task.archivedAt && (
              <button
                type="button"
                className={buttonClass}
                disabled={busy !== null}
                onClick={() =>
                  run("restore", () =>
                    api.tasks.restore(task.id, { rowVersion: task.rowVersion }),
                  )
                }
              >
                {busy === "restore" ? "Restoring..." : "Restore"}
              </button>
            )}
          </div>

          <section>
            <h4 className="mb-2 text-sm font-semibold text-slate-800">
              Assignments ({task.assignments.length})
            </h4>
            <ul className="space-y-3">
              {assignments.map((assignment) => (
                <AssignmentRow
                  key={assignment.id}
                  assignment={assignment}
                  nameOf={nameOf}
                  isMine={assignment.assigneeEmployeeId === myEmployeeId}
                  taskClosed={closed}
                  busy={busy}
                  rejecting={rejecting === assignment.id}
                  rejectReason={rejectReason}
                  setRejectReason={setRejectReason}
                  onStartReject={() => {
                    setRejecting(assignment.id);
                    setRejectReason("");
                  }}
                  onCancelReject={() => setRejecting(null)}
                  replacing={replacing === assignment.id}
                  replacementId={replacementId}
                  setReplacementId={setReplacementId}
                  people={people.filter(
                    (person) => person.employeeId !== assignment.assigneeEmployeeId,
                  )}
                  onStartReplace={() => {
                    setReplacing(assignment.id);
                    setReplacementId("");
                  }}
                  onCancelReplace={() => setReplacing(null)}
                  // Assignment actions: these send the ASSIGNMENT's own rowVersion (and X-Operation-Id, added by the client).
                  onAccept={() =>
                    run(`accept:${assignment.id}`, () =>
                      api.tasks.assignments.accept(task.id, assignment.id, {
                        rowVersion: assignment.rowVersion,
                      }),
                    )
                  }
                  onReject={() =>
                    run(`reject:${assignment.id}`, () =>
                      api.tasks.assignments.reject(task.id, assignment.id, {
                        rowVersion: assignment.rowVersion,
                        reason: rejectReason,
                      }),
                    )
                  }
                  onStart={() =>
                    run(`start:${assignment.id}`, () =>
                      api.tasks.assignments.start(task.id, assignment.id, {
                        rowVersion: assignment.rowVersion,
                      }),
                    )
                  }
                  onComplete={() =>
                    run(`complete:${assignment.id}`, () =>
                      api.tasks.assignments.complete(task.id, assignment.id, {
                        rowVersion: assignment.rowVersion,
                      }),
                    )
                  }
                  onWithdraw={() => {
                    if (window.confirm(`Withdraw ${nameOf(assignment.assigneeEmployeeId)} from this task?`)) {
                      run(`withdraw:${assignment.id}`, () =>
                        api.tasks.assignments.withdraw(task.id, assignment.id, {
                          rowVersion: assignment.rowVersion,
                        }),
                      );
                    }
                  }}
                  onReplace={() =>
                    run(`replace:${assignment.id}`, () =>
                      api.tasks.assignments.replace(task.id, assignment.id, {
                        rowVersion: assignment.rowVersion,
                        newAssigneeEmployeeId: replacementId,
                      }),
                    )
                  }
                />
              ))}
            </ul>
          </section>
        </div>
      </Modal>

      {editing && (
        <TaskFormModal
          task={task}
          people={people}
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

function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="rounded-lg bg-slate-50 p-3">
      <span className="block font-semibold text-slate-500">{label}</span>
      <span className="mt-1 block text-slate-800">{children}</span>
    </div>
  );
}

function AssignmentRow({
  assignment,
  nameOf,
  isMine,
  taskClosed,
  busy,
  rejecting,
  rejectReason,
  setRejectReason,
  onStartReject,
  onCancelReject,
  replacing,
  replacementId,
  setReplacementId,
  people,
  onStartReplace,
  onCancelReplace,
  onAccept,
  onReject,
  onStart,
  onComplete,
  onWithdraw,
  onReplace,
}: {
  assignment: TaskAssignment;
  nameOf: (employeeId: string | null | undefined) => string;
  isMine: boolean;
  taskClosed: boolean;
  busy: string | null;
  rejecting: boolean;
  rejectReason: string;
  setRejectReason: (value: string) => void;
  onStartReject: () => void;
  onCancelReject: () => void;
  replacing: boolean;
  replacementId: string;
  setReplacementId: (value: string) => void;
  people: ProfileListItem[];
  onStartReplace: () => void;
  onCancelReplace: () => void;
  onAccept: () => void;
  onReject: () => void;
  onStart: () => void;
  onComplete: () => void;
  onWithdraw: () => void;
  onReplace: () => void;
}) {
  const idle = busy === null;
  const terminal = isAssignmentTerminal(assignment);
  const active = !taskClosed && !terminal;

  // Which transitions to offer is a hint from the assignment's status; the backend still enforces who may do them.
  const canAccept = active && isMine && assignment.status === "PendingAcceptance";
  const canStart = active && isMine && assignment.status === "Accepted";
  const canComplete = active && isMine && assignment.status === "InProgress";

  return (
    <li className="rounded-lg border border-slate-200 p-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex flex-wrap items-center gap-2">
          <span className="font-semibold text-slate-900">
            {nameOf(assignment.assigneeEmployeeId)}
            {isMine && " (you)"}
          </span>
          <Badge tone={assignmentTone[assignment.status]}>{humanize(assignment.status)}</Badge>
          <Badge tone={timelineTone[assignment.timelineStatus]}>
            {humanize(assignment.timelineStatus)}
          </Badge>
        </div>
        <span className="text-slate-400">
          Assigned {formatInstant(assignment.assignedAt)} by {nameOf(assignment.assignedByEmployeeId)}
        </span>
      </div>

      <dl className="mt-2 grid gap-x-4 gap-y-1 text-slate-500 sm:grid-cols-2">
        {assignment.acceptedAt && <div>Accepted {formatInstant(assignment.acceptedAt)}</div>}
        {assignment.startedAt && <div>Started {formatInstant(assignment.startedAt)}</div>}
        {assignment.completedAt && <div>Completed {formatInstant(assignment.completedAt)}</div>}
        {assignment.rejectedAt && <div>Rejected {formatInstant(assignment.rejectedAt)}</div>}
        {assignment.withdrawnAt && (
          <div>
            Withdrawn {formatInstant(assignment.withdrawnAt)} by{" "}
            {nameOf(assignment.withdrawnByEmployeeId)}
          </div>
        )}
        {assignment.replacementAssignmentId && <div>Replaced by another assignment</div>}
      </dl>
      {assignment.rejectionReason && (
        <p className="mt-2 rounded bg-red-50 p-2 text-red-700">
          Rejection reason: {assignment.rejectionReason}
        </p>
      )}

      {active && (
        <div className="mt-3 flex flex-wrap gap-2">
          {canAccept && (
            <button type="button" className={primaryButtonClass} disabled={!idle} onClick={onAccept}>
              {busy === `accept:${assignment.id}` ? "Accepting..." : "Accept"}
            </button>
          )}
          {canAccept && !rejecting && (
            <button type="button" className={buttonClass} disabled={!idle} onClick={onStartReject}>
              Reject
            </button>
          )}
          {canStart && (
            <button type="button" className={primaryButtonClass} disabled={!idle} onClick={onStart}>
              {busy === `start:${assignment.id}` ? "Starting..." : "Start work"}
            </button>
          )}
          {canComplete && (
            <button type="button" className={primaryButtonClass} disabled={!idle} onClick={onComplete}>
              {busy === `complete:${assignment.id}` ? "Completing..." : "Mark complete"}
            </button>
          )}
          {active && (
            <>
              <button type="button" className={buttonClass} disabled={!idle} onClick={onWithdraw}>
                {busy === `withdraw:${assignment.id}` ? "Withdrawing..." : "Withdraw"}
              </button>
              {!replacing && (
                <button type="button" className={buttonClass} disabled={!idle} onClick={onStartReplace}>
                  Replace
                </button>
              )}
            </>
          )}
        </div>
      )}

      {rejecting && (
        <div className="mt-3 space-y-2">
          <label className="block font-medium text-slate-700">
            Reason for rejecting
            <textarea
              rows={2}
              maxLength={4000}
              value={rejectReason}
              onChange={(event) => setRejectReason(event.target.value)}
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            />
          </label>
          <div className="flex gap-2">
            <button
              type="button"
              className={primaryButtonClass}
              disabled={!idle || !rejectReason.trim()}
              onClick={onReject}
            >
              {busy === `reject:${assignment.id}` ? "Rejecting..." : "Confirm reject"}
            </button>
            <button type="button" className={buttonClass} onClick={onCancelReject}>
              Back
            </button>
          </div>
        </div>
      )}

      {replacing && (
        <div className="mt-3 space-y-2">
          <label className="block font-medium text-slate-700">
            New assignee
            <select
              value={replacementId}
              onChange={(event) => setReplacementId(event.target.value)}
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            >
              <option value="">Choose a person</option>
              {people.map((person) => (
                <option key={person.employeeId} value={person.employeeId}>
                  {person.displayName}
                </option>
              ))}
            </select>
          </label>
          <div className="flex gap-2">
            <button
              type="button"
              className={primaryButtonClass}
              disabled={!idle || !replacementId}
              onClick={onReplace}
            >
              {busy === `replace:${assignment.id}` ? "Replacing..." : "Confirm replace"}
            </button>
            <button type="button" className={buttonClass} onClick={onCancelReplace}>
              Back
            </button>
          </div>
        </div>
      )}
    </li>
  );
}
