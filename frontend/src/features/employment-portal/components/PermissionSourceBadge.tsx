import { Badge } from "@/shared/components/ui";
import type { PermissionSource } from "../utils/permission-sources.utils";

/** Teal = inherited from the committee; violet = granted to this member individually within that committee. */
export function PermissionSourceBadge({ source }: { source: PermissionSource }) {
  return source.kind === "committee" ? (
    <Badge tone="teal" dot>
      Committee: {source.committeeName}
    </Badge>
  ) : (
    <Badge tone="violet" dot>
      Individual grant ({source.committeeName})
    </Badge>
  );
}

export function PermissionSourceLegend() {
  return (
    <div className="flex flex-wrap items-center gap-3 text-[11px] text-muted">
      <span className="inline-flex items-center gap-1.5">
        <span aria-hidden className="h-2 w-2 rounded-full bg-asquare-primary" />
        Committee: inherited by every member of that committee
      </span>
      <span className="inline-flex items-center gap-1.5">
        <span aria-hidden className="h-2 w-2 rounded-full bg-asquare-accent" />
        Individual grant: configured for this employee only, within that committee
      </span>
    </div>
  );
}
