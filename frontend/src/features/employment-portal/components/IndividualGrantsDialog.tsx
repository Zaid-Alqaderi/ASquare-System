"use client";

import { useState } from "react";
import {
  committeesApi,
  newEmploymentMutationIds,
  type EmployeeCommitteeAccess,
  type PermissionDefinition,
} from "@/shared/lib/api";
import { PermissionChips, PermissionPicker } from "../committees/PermissionPicker";
import { describeError, isConflict } from "../errors";
import { extraGrantCodes } from "../utils/permission-sources.utils";
import { Modal, primaryButtonClass, secondaryButtonClass } from "../ui";

/**
 * Edits one employee's individual grants within one committee. Committee permissions are shown locked because a
 * member grant can only add to them (D-042). Saving replaces the member's grant set.
 */
export function IndividualGrantsDialog({
  employeeName,
  access,
  catalog,
  onClose,
  onSaved,
  onConflict,
}: {
  employeeName: string;
  access: EmployeeCommitteeAccess;
  catalog: PermissionDefinition[];
  onClose: () => void;
  onSaved: () => void;
  onConflict: () => void;
}) {
  const [selected, setSelected] = useState<string[]>(access.memberPermissionCodes);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const extras = extraGrantCodes(access.committeePermissionCodes, selected);
  const effective = [...new Set([...access.committeePermissionCodes, ...extras])].sort();

  async function save() {
    setBusy(true);
    setError("");
    try {
      await committeesApi.setMemberPermissions(
        access.committeeId,
        access.membershipId,
        { rowVersion: access.committeeRowVersion, permissionCodes: extras },
        newEmploymentMutationIds(),
      );
      onSaved();
    } catch (cause) {
      if (isConflict(cause)) {
        setError(
          `${describeError(cause, "The committee changed.")} The latest version was reloaded. Reopen this dialog and try again.`,
        );
        onConflict();
        return;
      }
      setError(describeError(cause, "Could not save the individual grants."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      wide
      title={`Individual grants for ${employeeName}`}
      description={`Within ${access.displayName}. Locked items come from the committee and apply to every member; the rest apply to ${employeeName} only.`}
      onClose={onClose}
    >
      <div className="grid gap-4">
        <PermissionPicker
          catalog={catalog}
          selected={selected}
          inherited={access.committeePermissionCodes}
          disabled={busy}
          onChange={setSelected}
        />
        <div className="grid gap-1 text-xs text-muted">
          Effective through {access.displayName}
          <PermissionChips codes={effective} catalog={catalog} />
        </div>
        {error ? (
          <p className="text-xs text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button type="button" className={secondaryButtonClass} onClick={onClose} disabled={busy}>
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
