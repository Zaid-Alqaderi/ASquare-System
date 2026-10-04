"use client";

import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import { Badge, Panel, UserAvatar } from "@/shared/components/ui";
import type { ProjectMemberSummary } from "@/shared/lib/api";
import { PROJECT_MEMBER_ROLE_LABEL } from "../../config";

const ROLE_TONE = { Manager: "violet", Member: "slate", Viewer: "slate" } as const;

/** Real member roster on the Overview tab - the header's avatar stack is a summary, this is the actual list. */
export function MembersCard({ members }: { members: ProjectMemberSummary[] }) {
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const membersHref = (() => {
    const params = new URLSearchParams(searchParams.toString());
    params.set("tab", "members");
    return `${pathname}?${params.toString()}`;
  })();

  return (
    <Panel title={`Members${members.length > 0 ? ` (${members.length})` : ""}`}>
      {members.length === 0 ? (
        <div className="px-5 pb-5">
          <p className="mb-2 text-xs text-muted">No members yet.</p>
          <Link
            href={membersHref}
            className="text-xs font-semibold text-asquare-accent hover:underline"
          >
            Add someone
          </Link>
        </div>
      ) : (
        <ul className="divide-y divide-asquare-border">
          {members.slice(0, 6).map((member) => (
            <li key={member.employeeId}>
              <Link
                href={membersHref}
                className="flex items-center justify-between gap-3 px-5 py-2.5 text-xs transition-colors duration-200 hover:bg-asquare-primary/5"
              >
                <div className="flex min-w-0 items-center gap-2.5">
                  <UserAvatar
                    name={member.name}
                    initials={member.initials ?? undefined}
                    size="sm"
                    showStatus={false}
                  />
                  <span className="truncate font-medium text-primary">{member.name}</span>
                </div>
                <Badge tone={ROLE_TONE[member.role]}>
                  {PROJECT_MEMBER_ROLE_LABEL[member.role]}
                </Badge>
              </Link>
            </li>
          ))}
          {members.length > 6 && (
            <li>
              <Link
                href={membersHref}
                className="block px-5 py-2.5 text-xs font-semibold text-asquare-accent hover:underline"
              >
                +{members.length - 6} more
              </Link>
            </li>
          )}
        </ul>
      )}
    </Panel>
  );
}
