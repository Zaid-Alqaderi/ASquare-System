"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState, type FormEvent } from "react";
import { Badge, Panel } from "@/shared/components/ui";
import {
  committeesApi,
  InternalApiError,
  newEmploymentMutationIds,
  type CommitteeDetail,
  type CommitteeMember,
  type PermissionDefinition,
} from "@/shared/lib/api";
import {
  hasRole,
  invalidateEffectivePermissions,
  useEffectivePermissions,
} from "@/shared/hooks/useEffectivePermissions";
import { describeError, isConflict } from "../errors";
import { PortalShell } from "../PortalShell";
import {
  dangerButtonClass,
  Field,
  formatDateTime,
  inputClass,
  primaryButtonClass,
  secondaryButtonClass,
} from "../ui";
import {
  AddMemberDialog,
  DeleteCommitteeDialog,
  MemberPermissionsDialog,
  RevokeMemberDialog,
} from "./CommitteeMemberDialogs";
import { PermissionChips, PermissionPicker } from "./PermissionPicker";

type MemberDialog =
  | { kind: "add" }
  | { kind: "revoke"; member: CommitteeMember }
  | { kind: "grants"; member: CommitteeMember };

const CONFLICT_MESSAGE =
  "The committee changed since it was loaded. The latest version is shown; review and try again.";

export function CommitteeDetailPage({ committeeId }: { committeeId: string }) {
  const [committee, setCommittee] = useState<CommitteeDetail | null>(null);
  const [catalog, setCatalog] = useState<PermissionDefinition[]>([]);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [dialog, setDialog] = useState<MemberDialog | null>(null);
  const [deleting, setDeleting] = useState(false);
  const canManage = hasRole(useEffectivePermissions(), "CEO");
  const router = useRouter();

  const load = useCallback(
    async (signal?: AbortSignal) => {
      setError("");
      try {
        const [detail, permissions] = await Promise.all([
          committeesApi.get(committeeId, signal),
          committeesApi.permissions(signal),
        ]);
        setCommittee(detail);
        setCatalog(permissions);
      } catch (cause) {
        if (!signal?.aborted) {
          setError(
            cause instanceof InternalApiError && cause.status === 404
              ? "That committee does not exist."
              : describeError(cause, "Could not load the committee."),
          );
        }
      }
    },
    [committeeId],
  );

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  function applySaved(next: CommitteeDetail, message: string) {
    setCommittee(next);
    setNotice(message);
    setDialog(null);
    invalidateEffectivePermissions();
  }

  async function onConflict() {
    setDialog(null);
    setNotice(CONFLICT_MESSAGE);
    await load();
  }

  if (!committee) {
    return (
      <PortalShell
        title="Committee"
        backHref="/employment-portal/committees"
        backLabel="Committees"
      >
        <p
          className={`text-sm ${error ? "text-asquare-destructive" : "text-muted"}`}
          role={error ? "alert" : undefined}
        >
          {error || "Loading committee…"}
        </p>
      </PortalShell>
    );
  }

  return (
    <PortalShell
      title={committee.displayName}
      sub={`${committee.code}${committee.isSystem ? " · system committee" : ""}`}
      backHref="/employment-portal/committees"
      backLabel="Committees"
      action={
        <Badge tone={committee.isActive ? "teal" : "red"} dot>
          {committee.isActive ? "Active" : "Inactive"}
        </Badge>
      }
    >
      {notice ? (
        <p className="text-sm text-muted" role="status">
          {notice}
        </p>
      ) : null}

      <CommitteeInfoPanel
        committee={committee}
        canManage={canManage}
        onSaved={(next) => applySaved(next, "Committee saved.")}
        onConflict={() => void onConflict()}
        onDelete={() => setDeleting(true)}
      />

      <CommitteePermissionsPanel
        key={committee.rowVersion}
        committee={committee}
        catalog={catalog}
        canManage={canManage}
        onSaved={(next) => applySaved(next, "Committee permissions saved.")}
        onConflict={() => void onConflict()}
      />

      <Panel
        title="Members"
        sub="Effective permissions combine the committee's permissions with each member's extra grants."
        action={
          canManage && committee.isActive ? (
            <button
              type="button"
              className={primaryButtonClass}
              onClick={() => setDialog({ kind: "add" })}
            >
              Add member
            </button>
          ) : null
        }
      >
        <div className="overflow-x-auto">
          <table className="w-full min-w-[820px]">
            <thead className="border-y border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
              <tr>
                <th className="px-5 py-3">Member</th>
                <th>Inherited</th>
                <th>Extra grants</th>
                <th>Effective</th>
                <th className="pr-5" />
              </tr>
            </thead>
            <tbody>
              {committee.members.length === 0 ? (
                <tr>
                  <td className="px-5 py-4 text-sm text-muted" colSpan={5}>
                    No active members.
                  </td>
                </tr>
              ) : null}
              {committee.members.map((member) => (
                <tr
                  key={member.membershipId}
                  className="border-b border-asquare-border align-top"
                >
                  <td className="px-5 py-4">
                    <p className="font-medium">{member.displayName}</p>
                    <p className="text-xs text-subtle">
                      #{member.employeeNumber} · since{" "}
                      {formatDateTime(member.startedAt)}
                    </p>
                  </td>
                  <td className="py-4 pr-3">
                    <PermissionChips
                      codes={committee.permissionCodes}
                      catalog={catalog}
                    />
                  </td>
                  <td className="py-4 pr-3">
                    <PermissionChips
                      codes={member.memberPermissionCodes}
                      catalog={catalog}
                    />
                  </td>
                  <td className="py-4 pr-3">
                    <PermissionChips
                      codes={member.effectivePermissionCodes}
                      catalog={catalog}
                      empty={committee.isActive ? "None" : "None (inactive)"}
                    />
                  </td>
                  <td className="py-4 pr-5">
                    {canManage ? (
                      <span className="flex justify-end gap-2">
                        <button
                          type="button"
                          className={secondaryButtonClass}
                          onClick={() => setDialog({ kind: "grants", member })}
                        >
                          Grants
                        </button>
                        <button
                          type="button"
                          className={secondaryButtonClass}
                          onClick={() => setDialog({ kind: "revoke", member })}
                        >
                          Remove
                        </button>
                      </span>
                    ) : null}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Panel>

      <Panel title="Permission history">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[720px]">
            <thead className="border-y border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
              <tr>
                <th className="px-5 py-3">Permission</th>
                <th>Applies to</th>
                <th>Granted</th>
                <th>Revoked</th>
              </tr>
            </thead>
            <tbody>
              {committee.permissionHistory.length === 0 ? (
                <tr>
                  <td className="px-5 py-4 text-sm text-muted" colSpan={4}>
                    No permission changes yet.
                  </td>
                </tr>
              ) : null}
              {committee.permissionHistory.map((grant) => (
                <tr key={grant.id} className="border-b border-asquare-border">
                  <td className="px-5 py-3 text-sm">{grant.permissionCode}</td>
                  <td className="text-sm">
                    {grant.membershipId
                      ? (committee.members.find(
                          (m) => m.membershipId === grant.membershipId,
                        )?.displayName ?? "Former member")
                      : "Committee"}
                  </td>
                  <td className="text-sm">{formatDateTime(grant.grantedAt)}</td>
                  <td className="text-sm">{formatDateTime(grant.revokedAt)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Panel>

      {dialog?.kind === "add" ? (
        <AddMemberDialog
          committee={committee}
          onClose={() => setDialog(null)}
          onSaved={(next) => applySaved(next, "Member added.")}
        />
      ) : null}
      {dialog?.kind === "revoke" ? (
        <RevokeMemberDialog
          committee={committee}
          member={dialog.member}
          onClose={() => setDialog(null)}
          onSaved={(next) => applySaved(next, "Member removed.")}
        />
      ) : null}
      {dialog?.kind === "grants" ? (
        <MemberPermissionsDialog
          committee={committee}
          member={dialog.member}
          catalog={catalog}
          onClose={() => setDialog(null)}
          onSaved={(next) => applySaved(next, "Member grants saved.")}
          onConflict={() => void onConflict()}
        />
      ) : null}
      {deleting ? (
        <DeleteCommitteeDialog
          committee={committee}
          onClose={() => setDeleting(false)}
          onDeleted={() => router.push("/employment-portal/committees")}
        />
      ) : null}
    </PortalShell>
  );
}

function CommitteeInfoPanel({
  committee,
  canManage,
  onSaved,
  onConflict,
  onDelete,
}: {
  committee: CommitteeDetail;
  canManage: boolean;
  onSaved: (committee: CommitteeDetail) => void;
  onConflict: () => void;
  onDelete: () => void;
}) {
  const [editing, setEditing] = useState(false);
  const [displayName, setDisplayName] = useState(committee.displayName);
  const [description, setDescription] = useState(committee.description ?? "");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  function startEditing() {
    setDisplayName(committee.displayName);
    setDescription(committee.description ?? "");
    setError("");
    setEditing(true);
  }

  async function run(action: () => Promise<CommitteeDetail>, fallback: string) {
    setBusy(true);
    setError("");
    try {
      onSaved(await action());
      setEditing(false);
    } catch (cause) {
      if (isConflict(cause)) {
        setEditing(false);
        onConflict();
        return;
      }
      setError(describeError(cause, fallback));
    } finally {
      setBusy(false);
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!displayName.trim()) {
      setError("Name is required.");
      return;
    }
    void run(
      () =>
        committeesApi.update(
          committee.id,
          {
            rowVersion: committee.rowVersion,
            displayName: displayName.trim(),
            description: description.trim() || null,
          },
          newEmploymentMutationIds(),
        ),
      "Could not save the committee.",
    );
  }

  const toggleActive = () =>
    void run(
      () =>
        committeesApi.setActive(
          committee.id,
          !committee.isActive,
          committee.rowVersion,
          newEmploymentMutationIds(),
        ),
      committee.isActive
        ? "Could not deactivate the committee."
        : "Could not reactivate the committee.",
    );

  return (
    <Panel
      title="Details"
      action={
        canManage && !editing ? (
          <span className="flex gap-2">
            <button
              type="button"
              className={secondaryButtonClass}
              onClick={startEditing}
            >
              Edit
            </button>
            {!committee.isSystem ? (
              <button
                type="button"
                className={
                  committee.isActive ? dangerButtonClass : secondaryButtonClass
                }
                onClick={toggleActive}
                disabled={busy}
              >
                {committee.isActive ? "Deactivate" : "Reactivate"}
              </button>
            ) : null}
            <button
              type="button"
              className={dangerButtonClass}
              onClick={onDelete}
              disabled={busy}
            >
              Delete
            </button>
          </span>
        ) : null
      }
    >
      {editing ? (
        <form className="grid gap-4 px-5 pb-5" onSubmit={submit}>
          <Field
            label="Name *"
            hint={committee.isSystem ? "A system committee cannot be renamed." : undefined}
          >
            <input
              required
              className={inputClass}
              value={displayName}
              maxLength={200}
              disabled={committee.isSystem}
              onChange={(e) => setDisplayName(e.target.value)}
            />
          </Field>
          <Field label="Description">
            <textarea
              className={inputClass}
              value={description}
              maxLength={2000}
              rows={3}
              onChange={(e) => setDescription(e.target.value)}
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
              onClick={() => setEditing(false)}
              disabled={busy}
            >
              Cancel
            </button>
            <button type="submit" className={primaryButtonClass} disabled={busy}>
              {busy ? "Saving…" : "Save"}
            </button>
          </div>
        </form>
      ) : (
        <div className="grid gap-2 px-5 pb-5 text-sm">
          <p className="whitespace-pre-wrap text-primary">
            {committee.description || (
              <span className="text-subtle">No description.</span>
            )}
          </p>
          <p className="text-xs text-subtle">
            Created {formatDateTime(committee.createdAt)} · updated{" "}
            {formatDateTime(committee.updatedAt)}
          </p>
          {error ? (
            <p className="text-xs text-asquare-destructive" role="alert">
              {error}
            </p>
          ) : null}
        </div>
      )}
    </Panel>
  );
}

function CommitteePermissionsPanel({
  committee,
  catalog,
  canManage,
  onSaved,
  onConflict,
}: {
  committee: CommitteeDetail;
  catalog: PermissionDefinition[];
  canManage: boolean;
  onSaved: (committee: CommitteeDetail) => void;
  onConflict: () => void;
}) {
  const [selected, setSelected] = useState<string[]>(committee.permissionCodes);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const dirty =
    selected.length !== committee.permissionCodes.length ||
    selected.some((code) => !committee.permissionCodes.includes(code));

  async function save() {
    setBusy(true);
    setError("");
    try {
      onSaved(
        await committeesApi.setPermissions(
          committee.id,
          { rowVersion: committee.rowVersion, permissionCodes: selected },
          newEmploymentMutationIds(),
        ),
      );
    } catch (cause) {
      if (isConflict(cause)) {
        onConflict();
        return;
      }
      setError(describeError(cause, "Could not save the permissions."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Panel
      title="Committee permissions"
      sub="Every active member inherits these."
      action={
        canManage ? (
          <span className="flex gap-2">
            <button
              type="button"
              className={secondaryButtonClass}
              onClick={() => setSelected(committee.permissionCodes)}
              disabled={!dirty || busy}
            >
              Reset
            </button>
            <button
              type="button"
              className={primaryButtonClass}
              onClick={() => void save()}
              disabled={!dirty || busy}
            >
              {busy ? "Saving…" : "Save permissions"}
            </button>
          </span>
        ) : null
      }
    >
      <div className="grid gap-3 px-5 pb-5">
        {canManage ? (
          <PermissionPicker
            catalog={catalog}
            selected={selected}
            disabled={busy}
            onChange={setSelected}
          />
        ) : (
          <PermissionChips codes={committee.permissionCodes} catalog={catalog} />
        )}
        {error ? (
          <p className="text-xs text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}
      </div>
    </Panel>
  );
}
