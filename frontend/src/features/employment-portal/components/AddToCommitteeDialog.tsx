"use client";

import { useEffect, useState, type FormEvent } from "react";
import {
  committeesApi,
  employmentApi,
  newEmploymentMutationIds,
  type CommitteeSummary,
  type EmploymentDetail,
  type PermissionDefinition,
} from "@/shared/lib/api";
import { invalidateEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import { PermissionChips, PermissionPicker } from "../committees/PermissionPicker";
import { describeError, isConflict } from "../errors";
import { extraGrantCodes } from "../utils/permission-sources.utils";
import { reasonSchema } from "../validation";
import { Field, inputClass, Modal, primaryButtonClass, secondaryButtonClass } from "../ui";

interface PendingGrants {
  committeeId: string;
  membershipId: string;
}

/**
 * Adds the employee to a committee, previewing what the committee grants, with optional individual grants on top.
 * Membership and grants are two backend calls; if only the first succeeds the membership stays and the grants can be
 * retried (or skipped) without adding the member twice.
 */
export function AddToCommitteeDialog({
  employee,
  onSuccess,
  onClose,
}: {
  employee: EmploymentDetail;
  onSuccess: (employee: EmploymentDetail) => void;
  onClose: () => void;
}) {
  const [committees, setCommittees] = useState<CommitteeSummary[] | null>(null);
  const [catalog, setCatalog] = useState<PermissionDefinition[]>([]);
  const [committeeId, setCommitteeId] = useState("");
  const [grants, setGrants] = useState<string[]>([]);
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [pending, setPending] = useState<PendingGrants | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    const held = new Set(
      employee.committeeHistory
        .filter((membership) => membership.endedAt === null)
        .map((membership) => membership.organizationalGroupId),
    );
    Promise.all([committeesApi.list(controller.signal), committeesApi.permissions(controller.signal)])
      .then(([list, permissions]) => {
        const available = list.filter((committee) => committee.isActive && !held.has(committee.id));
        setCommittees(available);
        setCatalog(permissions);
        setCommitteeId((current) => current || available[0]?.id || "");
      })
      .catch((cause) => {
        if (!controller.signal.aborted) {
          setError(describeError(cause, "Could not load committees."));
        }
      });
    return () => controller.abort();
  }, [employee.committeeHistory]);

  const committee = committees?.find((item) => item.id === committeeId) ?? null;
  const inherited = committee?.permissionCodes ?? [];
  const extras = extraGrantCodes(inherited, grants);
  const effective = [...new Set([...inherited, ...extras])].sort();

  async function finish() {
    invalidateEffectivePermissions();
    onSuccess(await employmentApi.get(employee.id));
  }

  async function saveGrants(target: PendingGrants) {
    const fresh = await committeesApi.get(target.committeeId);
    await committeesApi.setMemberPermissions(
      target.committeeId,
      target.membershipId,
      { rowVersion: fresh.rowVersion, permissionCodes: extras },
      newEmploymentMutationIds(),
    );
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError("");
    if (!committee) {
      setError("Choose a committee.");
      return;
    }
    const parsedReason = reasonSchema.safeParse(reason);
    if (!parsedReason.success) {
      setError(parsedReason.error.issues[0]?.message ?? "Reason is required.");
      return;
    }

    setBusy(true);
    let added: PendingGrants | null = null;
    try {
      const detail = await committeesApi.addMember(
        committee.id,
        { employeeId: employee.id, reason: parsedReason.data },
        newEmploymentMutationIds(),
      );
      const membership = detail.members.find((member) => member.employeeId === employee.id);
      added = membership ? { committeeId: committee.id, membershipId: membership.membershipId } : null;

      if (extras.length > 0 && added) {
        await committeesApi.setMemberPermissions(
          committee.id,
          added.membershipId,
          { rowVersion: detail.rowVersion, permissionCodes: extras },
          newEmploymentMutationIds(),
        );
      }
      await finish();
    } catch (cause) {
      if (added) {
        setPending(added);
        setError(
          `${employee.displayName} was added to ${committee.displayName}, but the individual grants were not saved: ${describeError(cause, "the request failed.")}`,
        );
      } else {
        setError(
          isConflict(cause)
            ? `${describeError(cause, "The request conflicted.")} Reload the page and try again.`
            : describeError(cause, "Could not add the committee membership."),
        );
      }
    } finally {
      setBusy(false);
    }
  }

  async function retryGrants() {
    if (!pending) return;
    setBusy(true);
    setError("");
    try {
      await saveGrants(pending);
      await finish();
    } catch (cause) {
      setError(`The individual grants still could not be saved: ${describeError(cause, "the request failed.")}`);
    } finally {
      setBusy(false);
    }
  }

  async function skipGrants() {
    setBusy(true);
    try {
      await finish();
    } catch (cause) {
      setError(describeError(cause, "Could not reload the employee."));
      setBusy(false);
    }
  }

  const locked = busy || pending !== null;

  return (
    <Modal
      wide
      title={`Add ${employee.displayName} to a committee`}
      description="The employee inherits everything the committee grants. Individual grants add access for this employee only."
      onClose={pending ? () => void skipGrants() : onClose}
    >
      <form className="grid gap-4" onSubmit={submit}>
        <Field label="Committee *">
          <select
            required
            className={inputClass}
            value={committeeId}
            disabled={locked || !committees || committees.length === 0}
            onChange={(e) => {
              setCommitteeId(e.target.value);
              setGrants([]);
            }}
          >
            {!committees ? <option value="">Loading committees…</option> : null}
            {committees?.length === 0 ? <option value="">No available committees</option> : null}
            {committees?.map((item) => (
              <option key={item.id} value={item.id}>
                {item.displayName}
                {item.isSystem ? " (system)" : ""}
              </option>
            ))}
          </select>
        </Field>

        {committee ? (
          <>
            <div className="grid gap-1 text-xs font-semibold text-muted">
              Inherited from {committee.displayName}
              <PermissionChips codes={inherited} catalog={catalog} empty="This committee grants no permissions." />
            </div>
            <fieldset className="grid gap-2">
              <legend className="mb-1 text-xs font-semibold text-muted">
                Individual grants (optional)
              </legend>
              <PermissionPicker
                catalog={catalog}
                selected={grants}
                inherited={inherited}
                disabled={locked}
                onChange={setGrants}
              />
            </fieldset>
            <div className="grid gap-1 text-xs text-muted">
              Effective through this committee
              <PermissionChips codes={effective} catalog={catalog} />
            </div>
          </>
        ) : null}

        <Field label="Reason *" hint="Recorded in the employee's audit history.">
          <textarea
            required
            className={inputClass}
            rows={2}
            maxLength={1000}
            value={reason}
            disabled={locked}
            onChange={(e) => setReason(e.target.value)}
          />
        </Field>

        {error ? (
          <p className="text-sm text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}

        <div className="flex justify-end gap-2">
          {pending ? (
            <>
              <button
                type="button"
                className={secondaryButtonClass}
                onClick={() => void skipGrants()}
                disabled={busy}
              >
                Skip grants
              </button>
              <button
                type="button"
                className={primaryButtonClass}
                onClick={() => void retryGrants()}
                disabled={busy}
              >
                {busy ? "Saving…" : "Retry grants"}
              </button>
            </>
          ) : (
            <>
              <button type="button" className={secondaryButtonClass} onClick={onClose} disabled={busy}>
                Cancel
              </button>
              <button
                type="submit"
                className={primaryButtonClass}
                disabled={busy || !committee}
              >
                {busy ? "Saving…" : "Add to committee"}
              </button>
            </>
          )}
        </div>
      </form>
    </Modal>
  );
}
