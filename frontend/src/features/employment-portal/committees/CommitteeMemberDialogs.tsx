"use client";

import { useEffect, useState, type FormEvent } from "react";
import {
  committeesApi,
  employmentApi,
  newEmploymentMutationIds,
  type CommitteeDetail,
  type CommitteeMember,
  type EmploymentListItem,
  type PermissionDefinition,
} from "@/shared/lib/api";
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
        <Field label="Search active employees">
          <input
            className={inputClass}
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Name, email or number"
          />
        </Field>
        <Field label="Employee *">
          <select
            required
            className={inputClass}
            value={employeeId}
            onChange={(e) => setEmployeeId(e.target.value)}
          >
            <option value="">Select…</option>
            {candidates.map((candidate) => (
              <option key={candidate.id} value={candidate.id}>
                {candidate.displayName} · #{candidate.employeeNumber}
              </option>
            ))}
          </select>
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
