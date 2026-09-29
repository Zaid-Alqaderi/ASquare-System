import Link from "next/link";
import { Badge } from "@/shared/components/ui";
import type { EmployeeCommitteeAccess, PermissionDefinition } from "@/shared/lib/api";
import { formatDateTime, secondaryButtonClass } from "../ui";

function CodeBadges({
  codes,
  catalog,
  tone,
  empty,
}: {
  codes: readonly string[];
  catalog: readonly PermissionDefinition[];
  tone: "teal" | "violet";
  empty: string;
}) {
  if (codes.length === 0) {
    return <span className="text-xs text-subtle">{empty}</span>;
  }
  return (
    <span className="flex flex-wrap gap-1">
      {codes.map((code) => (
        <span key={code} title={code}>
          <Badge tone={tone}>
            {catalog.find((permission) => permission.code === code)?.displayName ?? code}
          </Badge>
        </span>
      ))}
    </span>
  );
}

/** One active committee membership: what the committee gives, what this member gets individually, and CEO actions. */
export function CommitteeMembershipCard({
  access,
  catalog,
  canManage,
  onEditGrants,
  onRemove,
}: {
  access: EmployeeCommitteeAccess;
  catalog: readonly PermissionDefinition[];
  canManage: boolean;
  onEditGrants: () => void;
  onRemove: () => void;
}) {
  return (
    <article className="rounded-xl border border-asquare-border bg-asquare-panel p-4">
      <header className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <Link
            href={`/employment-portal/committees/${access.committeeId}`}
            className="text-sm font-semibold text-primary hover:underline"
          >
            {access.displayName}
          </Link>
          <p className="text-[11px] text-subtle">
            {access.code}
            {access.isSystem ? " · system" : ""} · member since {formatDateTime(access.startedAt)}
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {access.isActive ? null : (
            <Badge tone="amber" dot>
              Committee inactive: grants nothing
            </Badge>
          )}
          {canManage ? (
            <>
              <button type="button" className={secondaryButtonClass} onClick={onEditGrants}>
                Edit individual grants
              </button>
              <button
                type="button"
                className="px-2 text-xs font-semibold text-asquare-destructive hover:underline"
                onClick={onRemove}
              >
                Remove
              </button>
            </>
          ) : null}
        </div>
      </header>
      <dl className={`mt-3 grid gap-3 sm:grid-cols-2 ${access.isActive ? "" : "opacity-60"}`}>
        <div>
          <dt className="mb-1 text-[11px] font-semibold uppercase tracking-wider text-muted">
            From the committee
          </dt>
          <dd>
            <CodeBadges
              codes={access.committeePermissionCodes}
              catalog={catalog}
              tone="teal"
              empty="The committee grants no permissions."
            />
          </dd>
        </div>
        <div>
          <dt className="mb-1 text-[11px] font-semibold uppercase tracking-wider text-muted">
            Individual grants
          </dt>
          <dd>
            <CodeBadges
              codes={access.memberPermissionCodes}
              catalog={catalog}
              tone="violet"
              empty="None for this employee."
            />
          </dd>
        </div>
      </dl>
    </article>
  );
}
