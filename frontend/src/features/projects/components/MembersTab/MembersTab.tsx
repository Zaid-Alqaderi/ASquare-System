"use client";

import { useEffect, useMemo, useState } from "react";
import { Notice } from "@/shared/components/data-panels/Notice";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import { Badge, UserAvatar } from "@/shared/components/ui";
import type { ProjectMemberRole, ProjectMemberSummary } from "@/shared/lib/api";
import { PROJECT_MEMBER_ROLES } from "@/shared/lib/api/types/projects.types";
import { PROJECT_MEMBER_ROLE_LABEL } from "../../config";
import { useProjectMembers } from "../../hooks";

const ROLE_TONE = { Manager: "violet", Member: "slate", Viewer: "slate" } as const;

function AddMemberControl({
  existingEmployeeIds,
  adding,
  onAdd,
}: {
  existingEmployeeIds: Set<string>;
  adding: boolean;
  onAdd: (employeeId: string, role: ProjectMemberRole) => Promise<boolean>;
}) {
  const directory = useEmployeeDirectory();
  const [open, setOpen] = useState(false);
  const [employeeId, setEmployeeId] = useState("");
  const [role, setRole] = useState<ProjectMemberRole>("Member");

  const candidates = useMemo(
    () =>
      directory.people
        .filter((person) => !existingEmployeeIds.has(person.employeeId))
        .sort((a, b) => a.displayName.localeCompare(b.displayName)),
    [directory.people, existingEmployeeIds],
  );

  if (!open) {
    return (
      <button
        type="button"
        onClick={() => setOpen(true)}
        className="min-h-9 cursor-pointer rounded-lg bg-asquare-primary px-3 text-xs font-semibold text-on-primary transition-colors duration-200 hover:bg-asquare-primary-600"
      >
        + Add member
      </button>
    );
  }

  const submit = async () => {
    if (!employeeId) return;
    const ok = await onAdd(employeeId, role);
    if (ok) {
      setEmployeeId("");
      setRole("Member");
      setOpen(false);
    }
  };

  return (
    <div className="flex flex-wrap items-center gap-2 rounded-lg border border-asquare-border bg-asquare-panel p-2">
      <select
        aria-label="Employee to add"
        value={employeeId}
        onChange={(event) => setEmployeeId(event.target.value)}
        className="min-h-9 min-w-48 cursor-pointer rounded-lg border border-asquare-input bg-asquare-panel px-2.5 py-1.5 text-xs text-primary outline-none focus:border-asquare-primary"
      >
        <option value="">
          {directory.loading ? "Loading people..." : "Select a person"}
        </option>
        {candidates.map((person) => (
          <option key={person.employeeId} value={person.employeeId}>
            {person.displayName}
          </option>
        ))}
      </select>
      <select
        aria-label="Role"
        value={role}
        onChange={(event) => setRole(event.target.value as ProjectMemberRole)}
        className="min-h-9 cursor-pointer rounded-lg border border-asquare-input bg-asquare-panel px-2.5 py-1.5 text-xs text-primary outline-none focus:border-asquare-primary"
      >
        {PROJECT_MEMBER_ROLES.map((value) => (
          <option key={value} value={value}>
            {PROJECT_MEMBER_ROLE_LABEL[value]}
          </option>
        ))}
      </select>
      <button
        type="button"
        disabled={!employeeId || adding}
        onClick={submit}
        className="min-h-9 cursor-pointer rounded-lg bg-asquare-primary px-3 text-xs font-semibold text-on-primary transition-colors duration-200 hover:bg-asquare-primary-600 disabled:cursor-not-allowed disabled:opacity-50"
      >
        {adding ? "Adding..." : "Add"}
      </button>
      <button
        type="button"
        onClick={() => setOpen(false)}
        className="cursor-pointer text-xs font-semibold text-muted hover:text-primary"
      >
        Cancel
      </button>
    </div>
  );
}

export function MembersTab({
  projectId,
  canManage,
  onMembersChanged,
}: {
  projectId: string;
  canManage: boolean;
  /** Keeps the sticky header's avatar stack and the Overview tab's Members card in sync with this tab's own
   * fetch, since they read from a separate, single overview payload rather than this tab's live list. */
  onMembersChanged?: (members: ProjectMemberSummary[]) => void;
}) {
  const { items, loading, error, removingId, remove, adding, add } =
    useProjectMembers(projectId);
  const existingEmployeeIds = useMemo(
    () => new Set(items.map((member) => member.employeeId)),
    [items],
  );

  useEffect(() => {
    if (!loading) onMembersChanged?.(items);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [items, loading]);

  if (loading) {
    return (
      <div className="space-y-2" aria-hidden>
        {Array.from({ length: 4 }).map((_, index) => (
          <div
            key={index}
            className="h-14 animate-pulse rounded-xl border border-asquare-border bg-asquare-muted/40"
          />
        ))}
      </div>
    );
  }

  if (error) return <Notice tone="error">{error}</Notice>;

  return (
    <div className="space-y-3">
      {canManage && (
        <AddMemberControl existingEmployeeIds={existingEmployeeIds} adding={adding} onAdd={add} />
      )}

      {items.length === 0 ? (
        <p className="rounded-xl border border-dashed border-asquare-border px-4 py-10 text-center text-xs text-subtle">
          No members yet.
        </p>
      ) : (
        <ul className="divide-y divide-asquare-border rounded-xl border border-asquare-border bg-asquare-panel shadow-card">
          {items.map((member) => (
            <li
              key={member.employeeId}
              className="flex items-center justify-between gap-3 px-4 py-3 text-xs"
            >
              <div className="flex min-w-0 items-center gap-3">
                <UserAvatar
                  name={member.name}
                  initials={member.initials ?? undefined}
                  size="sm"
                  showStatus={false}
                />
                <span className="truncate font-medium text-primary">{member.name}</span>
              </div>
              <div className="flex shrink-0 items-center gap-3">
                <Badge tone={ROLE_TONE[member.role]}>
                  {PROJECT_MEMBER_ROLE_LABEL[member.role]}
                </Badge>
                {canManage && member.role !== "Manager" && (
                  <button
                    type="button"
                    disabled={removingId === member.employeeId}
                    onClick={() => remove(member.employeeId)}
                    className="cursor-pointer text-[11px] font-semibold text-asquare-destructive transition-opacity duration-200 hover:opacity-80 disabled:cursor-not-allowed disabled:opacity-50"
                  >
                    Remove
                  </button>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
