"use client";

import { useEffect, useMemo, useState } from "react";
import { FiSearch } from "react-icons/fi";
import { Notice } from "@/shared/components/data-panels/Notice";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import { Avatar, Badge, ProfileAvatarLink, UserAvatar } from "@/shared/components/ui";
import {
  todayDateString,
  useLeaveUnavailableIds,
} from "@/shared/hooks/useLeaveAvailability";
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
  const [search, setSearch] = useState("");
  const [role, setRole] = useState<ProjectMemberRole>("Member");
  const unavailableIds = useLeaveUnavailableIds(
    directory.people.map((person) => person.employeeId),
    todayDateString(),
  );

  const candidates = useMemo(() => {
    const needle = search.trim().toLowerCase();
    const unavailable = new Set(unavailableIds);
    return directory.people
      .filter((person) => !existingEmployeeIds.has(person.employeeId))
      .filter((person) => !unavailable.has(person.employeeId))
      .filter((person) => !needle || person.displayName.toLowerCase().includes(needle))
      .sort((a, b) => a.displayName.localeCompare(b.displayName));
  }, [directory.people, existingEmployeeIds, search, unavailableIds]);
  const selectedPerson = directory.people.find((person) => person.employeeId === employeeId) ?? null;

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
      setSearch("");
      setRole("Member");
      setOpen(false);
    }
  };

  return (
    <div className="space-y-2 rounded-lg border border-asquare-border bg-asquare-panel p-2">
      <div className="flex flex-wrap items-center gap-2">
        <div className="relative min-w-48 flex-1">
          <FiSearch aria-hidden className="pointer-events-none absolute left-2 top-1/2 -translate-y-1/2 text-subtle" />
          <input
            placeholder={directory.loading ? "Loading people..." : "Search people"}
            value={selectedPerson ? selectedPerson.displayName : search}
            onChange={(event) => {
              setEmployeeId("");
              setSearch(event.target.value);
            }}
            className="w-full rounded-lg border border-asquare-input bg-asquare-panel py-1.5 pl-7 pr-2 text-xs text-primary outline-none focus:border-asquare-primary"
          />
        </div>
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
      {!selectedPerson && search.trim() && (
        <div className="max-h-40 space-y-0.5 overflow-y-auto rounded-lg border border-asquare-border bg-asquare-muted/20 p-1">
          {candidates.length === 0 ? (
            <p className="px-1 py-2 text-xs text-subtle">No matching people.</p>
          ) : (
            candidates.map((person) => (
              <button
                key={person.employeeId}
                type="button"
                onClick={() => {
                  setEmployeeId(person.employeeId);
                  setSearch("");
                }}
                className="flex w-full items-center gap-2 rounded-lg px-2 py-1.5 text-left text-xs text-muted transition-colors duration-150 hover:bg-asquare-primary/5 hover:text-primary"
              >
                <Avatar name={person.displayName} employeeId={person.employeeId} size="sm" />
                <span className="min-w-0 flex-1 truncate font-medium">{person.displayName}</span>
              </button>
            ))
          )}
        </div>
      )}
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
                <ProfileAvatarLink employeeId={member.employeeId}>
                  <UserAvatar
                    name={member.name}
                    employeeId={member.employeeId}
                    size="sm"
                    showStatus={false}
                  />
                </ProfileAvatarLink>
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
