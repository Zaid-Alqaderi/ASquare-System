"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { Badge, Panel } from "@/shared/components/ui";
import {
  committeesApi,
  type CommitteeSummary,
  type PermissionDefinition,
} from "@/shared/lib/api";
import {
  hasRole,
  useEffectivePermissions,
} from "@/shared/hooks/useEffectivePermissions";
import { describeError } from "../errors";
import { PortalShell } from "../PortalShell";
import { primaryButtonClass } from "../ui";
import { CreateCommitteeDialog } from "./CreateCommitteeDialog";
import { PermissionChips } from "./PermissionPicker";

export function CommitteesPage() {
  const [committees, setCommittees] = useState<CommitteeSummary[] | null>(
    null,
  );
  const [catalog, setCatalog] = useState<PermissionDefinition[]>([]);
  const [error, setError] = useState("");
  const [creating, setCreating] = useState(false);
  const canManage = hasRole(useEffectivePermissions(), "CEO");

  const load = useCallback(async (signal?: AbortSignal) => {
    setError("");
    try {
      const [list, permissions] = await Promise.all([
        committeesApi.list(signal),
        committeesApi.permissions(signal),
      ]);
      setCommittees(list);
      setCatalog(permissions);
    } catch (cause) {
      if (!signal?.aborted) {
        setError(describeError(cause, "Could not load committees."));
      }
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  return (
    <PortalShell
      title="Committees"
      sub="Committees group permissions; members inherit them and may hold extra grants."
      backHref="/employment-portal"
      backLabel="Employment Portal"
      action={
        canManage ? (
          <button
            type="button"
            className={primaryButtonClass}
            onClick={() => setCreating(true)}
            disabled={catalog.length === 0}
          >
            New committee
          </button>
        ) : null
      }
    >
      <Panel title="All committees">
        {error ? (
          <p
            className="px-5 pb-4 text-sm text-asquare-destructive"
            role="alert"
          >
            {error}
          </p>
        ) : null}
        <div className="overflow-x-auto">
          <table className="w-full min-w-[720px]">
            <thead className="border-y border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
              <tr>
                <th className="px-5 py-3">Committee</th>
                <th>Permissions</th>
                <th>Members</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              {!committees && !error ? (
                <tr>
                  <td className="px-5 py-4 text-sm text-muted" colSpan={4}>
                    Loading committees…
                  </td>
                </tr>
              ) : null}
              {committees?.length === 0 ? (
                <tr>
                  <td className="px-5 py-4 text-sm text-muted" colSpan={4}>
                    No committees yet.
                  </td>
                </tr>
              ) : null}
              {committees?.map((committee) => (
                <tr
                  key={committee.id}
                  className="border-b border-asquare-border align-top"
                >
                  <td className="px-5 py-4">
                    <Link
                      className="font-medium hover:underline"
                      href={`/employment-portal/committees/${committee.id}`}
                    >
                      {committee.displayName}
                    </Link>
                    <p className="text-xs text-subtle">
                      {committee.code}
                      {committee.isSystem ? " · system" : ""}
                    </p>
                  </td>
                  <td className="py-4 pr-4">
                    <PermissionChips
                      codes={committee.permissionCodes}
                      catalog={catalog}
                    />
                  </td>
                  <td className="py-4 text-sm">{committee.activeMemberCount}</td>
                  <td className="py-4">
                    <Badge tone={committee.isActive ? "teal" : "red"} dot>
                      {committee.isActive ? "Active" : "Inactive"}
                    </Badge>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Panel>

      {creating ? (
        <CreateCommitteeDialog
          catalog={catalog}
          onClose={() => setCreating(false)}
          onCreated={() => {
            setCreating(false);
            void load();
          }}
        />
      ) : null}
    </PortalShell>
  );
}
