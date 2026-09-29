"use client";

import Link from "next/link";
import { Fragment, useEffect, useMemo, useState } from "react";
import { Panel } from "@/shared/components/ui";
import {
  committeesApi,
  type CommitteeSummary,
  type PermissionDefinition,
} from "@/shared/lib/api";
import { describeError } from "../errors";
import { PortalShell } from "../PortalShell";

/**
 * Read-only overview: which active committee grants which catalog permission. Individual member grants are
 * per-employee and live on each employee's Access tab and each committee's member list.
 */
export function PermissionMatrixPage() {
  const [committees, setCommittees] = useState<CommitteeSummary[] | null>(null);
  const [catalog, setCatalog] = useState<PermissionDefinition[]>([]);
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    void (async () => {
      try {
        const [list, permissions] = await Promise.all([
          committeesApi.list(controller.signal),
          committeesApi.permissions(controller.signal),
        ]);
        setCommittees(list.filter((committee) => committee.isActive));
        setCatalog(permissions);
      } catch (cause) {
        if (!controller.signal.aborted) {
          setError(describeError(cause, "Could not load permissions."));
        }
      }
    })();
    return () => controller.abort();
  }, []);

  const modules = useMemo(() => {
    const groups = new Map<string, PermissionDefinition[]>();
    for (const permission of catalog) {
      groups.set(permission.module, [...(groups.get(permission.module) ?? []), permission]);
    }
    return [...groups.entries()];
  }, [catalog]);

  const grants = useMemo(
    () => new Map((committees ?? []).map((c) => [c.id, new Set(c.permissionCodes)])),
    [committees],
  );

  return (
    <PortalShell
      title="Permissions"
      sub="Which committee grants what. Permissions only add access; members may also hold individual grants on top of their committee's."
    >
      <Panel
        title="Permission matrix"
        sub="Rows are permissions, columns are active committees. Individual grants are shown on each employee's Access tab."
      >
        {error ? (
          <p className="px-5 pb-4 text-sm text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}
        {!committees && !error ? (
          <p className="px-5 pb-5 text-sm text-muted">Loading permissions…</p>
        ) : null}
        {committees && committees.length === 0 ? (
          <p className="px-5 pb-5 text-sm text-muted">No active committees.</p>
        ) : null}
        {committees && committees.length > 0 ? (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[640px]">
              <thead className="border-y border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
                <tr>
                  <th className="px-5 py-3">Permission</th>
                  {committees.map((committee) => (
                    <th key={committee.id} className="px-3 py-3 text-center">
                      <Link
                        className="normal-case tracking-normal text-primary hover:underline"
                        href={`/employment-portal/committees/${committee.id}`}
                      >
                        {committee.displayName}
                      </Link>
                      <span className="block font-normal normal-case tracking-normal text-subtle">
                        {committee.activeMemberCount} member
                        {committee.activeMemberCount === 1 ? "" : "s"}
                      </span>
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {modules.map(([module, permissions]) => (
                  <Fragment key={module}>
                    <tr className="bg-asquare-muted/60">
                      <th
                        colSpan={committees.length + 1}
                        scope="colgroup"
                        className="px-5 py-2 text-left text-[11px] font-semibold uppercase tracking-wider text-muted"
                      >
                        {module}
                      </th>
                    </tr>
                    {permissions.map((permission) => (
                      <tr key={permission.code} className="border-b border-asquare-border">
                        <th scope="row" className="px-5 py-3 text-left font-normal">
                          <span className="text-sm font-medium text-primary">
                            {permission.displayName}
                          </span>
                          <span className="block text-[11px] text-subtle">
                            {permission.description}
                          </span>
                        </th>
                        {committees.map((committee) => {
                          const granted = grants.get(committee.id)?.has(permission.code) ?? false;
                          return (
                            <td key={committee.id} className="px-3 py-3 text-center">
                              {granted ? (
                                <span
                                  className="inline-flex h-6 w-6 items-center justify-center rounded-full bg-asquare-muted text-sm font-semibold text-asquare-primary"
                                  aria-label={`${committee.displayName} grants ${permission.displayName}`}
                                >
                                  ✓
                                </span>
                              ) : (
                                <span className="text-subtle" aria-label="Not granted">
                                  –
                                </span>
                              )}
                            </td>
                          );
                        })}
                      </tr>
                    ))}
                  </Fragment>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}
      </Panel>
    </PortalShell>
  );
}
