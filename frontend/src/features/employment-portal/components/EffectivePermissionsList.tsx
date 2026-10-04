import type { SourcedPermissionGroup } from "../utils/permission-sources.utils";
import { PermissionSourceBadge, PermissionSourceLegend } from "./PermissionSourceBadge";

/** Effective permissions grouped by module, each with the committee(s) or individual grant(s) providing it. */
export function EffectivePermissionsList({
  groups,
  empty = "No permissions. Add the employee to a committee to grant access.",
  showLegend = true,
}: {
  groups: readonly SourcedPermissionGroup[];
  empty?: string;
  showLegend?: boolean;
}) {
  if (groups.length === 0) {
    return <p className="text-sm text-muted">{empty}</p>;
  }

  return (
    <div className="grid gap-4">
      {showLegend ? <PermissionSourceLegend /> : null}
      {groups.map((group) => (
        <section key={group.module} aria-label={group.module}>
          <h4 className="mb-1 text-[11px] font-semibold uppercase tracking-wider text-muted">
            {group.module}
          </h4>
          <ul className="divide-y divide-asquare-border rounded-lg border border-asquare-border">
            {group.permissions.map((permission) => (
              <li
                key={permission.code}
                className="flex flex-wrap items-start justify-between gap-2 px-3 py-2.5"
              >
                <div className="min-w-0">
                  <p className="text-sm font-medium text-primary" title={permission.code}>
                    {permission.displayName}
                  </p>
                  {permission.description ? (
                    <p className="text-[11px] text-subtle">{permission.description}</p>
                  ) : null}
                </div>
                <div className="flex flex-wrap justify-end gap-1">
                  {permission.sources.map((source) => (
                    <PermissionSourceBadge
                      key={`${source.kind}-${source.committeeId}`}
                      source={source}
                    />
                  ))}
                </div>
              </li>
            ))}
          </ul>
        </section>
      ))}
    </div>
  );
}
