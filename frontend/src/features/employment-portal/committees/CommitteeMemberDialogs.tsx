"use client";

import { useEffect, useState, type FormEvent } from "react";
import { FiSearch } from "react-icons/fi";
import {
  committeesApi,
  employmentApi,
  newEmploymentMutationIds,
  type CommitteeDetail,
  type CommitteeMember,
  type EmploymentListItem,
  type PermissionDefinition,
} from "@/shared/lib/api";
import { Avatar } from "@/shared/components/ui";
import { describeError, isConflict } from "../errors";
import {
  Field,
  inputClass,
  Modal,
  primaryButtonClass,
  secondaryButtonClass,
  dangerButtonClass,
} from "../ui";
import { PermissionChips, PermissionPicker } from "./PermissionPicker";

interface DialogBase {
  committee: CommitteeDetail;
  onClose: () => void;
  onSaved: (committee: CommitteeDetail) => void;
}

export function AddMemberDialog({ committee, onClose, onSaved }: DialogBase) {
  const [search, setSearch] = useState("");
  const [candidates, setCandidates] = useState<EmploymentListItem[]>([]);
  const [employeeId, setEmployeeId] = useState("");
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    const memberIds = new Set(committee.members.map((m) => m.employeeId));
    const timer = setTimeout(() => {
      employmentApi
        .list(
          {
            status: "Active",
            pageSize: 25,
            search: search.trim() || undefined,
          },
          controller.signal,
        )
        .then((result) =>
          setCandidates(
            result.items.filter((item) => !memberIds.has(item.id)),
          ),
        )
        .catch((cause) => {
          if (!controller.signal.aborted) {
            setError(describeError(cause, "Could not search employees."));
          }
        });
    }, 250);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [search, committee.members]);

  const selectedCandidate = candidates.find((candidate) => candidate.id === employeeId) ?? null;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!employeeId) {
      setError("Choose an employee.");
      return;
    }
    if (!reason.trim()) {
      setError("A reason is required.");
      return;
    }

    setBusy(true);
    setError("");
    try {
      onSaved(
        await committeesApi.addMember(
          committee.id,
          { employeeId, reason: reason.trim() },
          newEmploymentMutationIds(),
        ),
      );
    } catch (cause) {
      setError(describeError(cause, "Could not add the member."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      title={`Add member to ${committee.displayName}`}
      description="The employee inherits the committee's permissions immediately."
      onClose={onClose}
    >
      <form className="grid gap-4" onSubmit={submit}>

        <Field label="Employee *">
          <div className="relative">
            <FiSearch aria-hidden className="pointer-events-none absolute left-2 top-1/2 -translate-y-1/2 text-subtle" />
            <input
              placeholder="Search people"
              value={selectedCandidate ? selectedCandidate.displayName : search}
              onChange={(e) => {
                setEmployeeId("");
                setSearch(e.target.value);
              }}
              className={`${inputClass} pl-7`}
            />
          </div>
          {!selectedCandidate && (
            <div className="mt-1 max-h-40 space-y-0.5 overflow-y-auto rounded-lg border border-asquare-border bg-asquare-muted/20 p-1">
              {candidates.length === 0 ? (
                <p className="px-1 py-2 text-xs text-subtle">No matching people.</p>
              ) : (
                candidates.map((candidate) => (
                  <button
                    key={candidate.id}
                    type="button"
                    onClick={() => {
                      setEmployeeId(candidate.id);
                      setSearch("");
                    }}
                    className="flex w-full items-center gap-2 rounded-lg px-2 py-1.5 text-left text-xs text-muted transition-colors duration-150 hover:bg-asquare-primary/5 hover:text-primary"
                  >
                    <Avatar name={candidate.displayName} employeeId={candidate.id} gender={candidate.gender} size="sm" />
                    <span className="min-w-0 flex-1 truncate font-medium">
                      {candidate.displayName} · #{candidate.employeeNumber}
                    </span>
                  </button>
                ))
              )}
            </div>
          )}
        </Field>
        <Field label="Reason *">
          <input
            required
            className={inputClass}
            value={reason}
            maxLength={1000}
            onChange={(e) => setReason(e.target.value)}
          />
        </Field>
        {error ? (
          <p className="text-xs text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onClose}
            disabled={busy}
          >
            Cancel
          </button>
          <button type="submit" className={primaryButtonClass} disabled={busy}>
            {busy ? "Adding…" : "Add member"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

export function RevokeMemberDialog({
  committee,
  member,
  onClose,
  onSaved,
}: DialogBase & { member: CommitteeMember }) {
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!reason.trim()) {
      setError("A reason is required.");
      return;
    }

    setBusy(true);
    setError("");
    try {
      onSaved(
        await committeesApi.revokeMember(
          committee.id,
          member.membershipId,
          { reason: reason.trim() },
          newEmploymentMutationIds(),
        ),
      );
    } catch (cause) {
      setError(describeError(cause, "Could not remove the member."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      title={`Remove ${member.displayName}`}
      description="Ends the membership and revokes the member's extra grants. History is kept."
      onClose={onClose}
    >
      <form className="grid gap-4" onSubmit={submit}>
        <Field label="Reason *">
          <input
            required
            className={inputClass}
            value={reason}
            maxLength={1000}
            onChange={(e) => setReason(e.target.value)}
          />
        </Field>
        {error ? (
          <p className="text-xs text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onClose}
            disabled={busy}
          >
            Cancel
          </button>
          <button type="submit" className={dangerButtonClass} disabled={busy}>
            {busy ? "Removing…" : "Remove member"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

export function DeleteCommitteeDialog({
  committee,
  onClose,
  onDeleted,
}: {
  committee: CommitteeDetail;
  onClose: () => void;
  onDeleted: () => void;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const hasMembers = committee.members.length > 0;

  async function confirmDelete() {
    setBusy(true);
    setError("");
    try {
      await committeesApi.remove(
        committee.id,
        committee.rowVersion,
        newEmploymentMutationIds(),
      );
      onDeleted();
    } catch (cause) {
      setError(describeError(cause, "Could not delete the committee."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      title={`Delete ${committee.displayName}`}
      description="This permanently removes the committee and its permission grants. This cannot be undone."
      onClose={onClose}
    >
      <div className="grid gap-4">
        {hasMembers ? (
          <p className="text-xs text-asquare-destructive" role="alert">
            Remove all members before deleting this committee.
          </p>
        ) : null}
        {error ? (
          <p className="text-xs text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onClose}
            disabled={busy}
          >
            Cancel
          </button>
          <button
            type="button"
            className={dangerButtonClass}
            onClick={() => void confirmDelete()}
            disabled={busy || hasMembers}
          >
            {busy ? "Deleting…" : "Delete committee"}
          </button>
        </div>
      </div>
    </Modal>
  );
}

export function MemberPermissionsDialog({
  committee,
  member,
  catalog,
  onClose,
  onSaved,
  onConflict,
}: DialogBase & {
  member: CommitteeMember;
  catalog: PermissionDefinition[];
  onConflict: () => void;
}) {
  const [selected, setSelected] = useState<string[]>(
    member.memberPermissionCodes,
  );
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const effective = [...new Set([...committee.permissionCodes, ...selected])]
    .sort();

  async function save() {
    setBusy(true);
    setError("");
    try {
      onSaved(
        await committeesApi.setMemberPermissions(
          committee.id,
          member.membershipId,
          {
            rowVersion: committee.rowVersion,
            permissionCodes: selected.filter(
              (code) => !committee.permissionCodes.includes(code),
            ),
          },
          newEmploymentMutationIds(),
        ),
      );
    } catch (cause) {
      if (isConflict(cause)) {
        onConflict();
        return;
      }
      setError(describeError(cause, "Could not save the member's grants."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      title={`Extra permissions for ${member.displayName}`}
      description="Extra grants add to the committee's permissions; they never remove any."
      onClose={onClose}
    >
      <div className="grid gap-4">
        <PermissionPicker
          catalog={catalog}
          selected={selected}
          inherited={committee.permissionCodes}
          disabled={busy}
          onChange={setSelected}
        />
        <div className="grid gap-1 text-xs text-muted">
          Effective in this committee
          <PermissionChips codes={effective} catalog={catalog} />
        </div>
        {error ? (
          <p className="text-xs text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onClose}
            disabled={busy}
          >
            Cancel
          </button>
          <button
            type="button"
            className={primaryButtonClass}
            onClick={() => void save()}
            disabled={busy}
          >
            {busy ? "Saving…" : "Save grants"}
          </button>
        </div>
      </div>
    </Modal>
  );
}
