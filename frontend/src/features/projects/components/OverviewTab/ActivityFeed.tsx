import { Panel, ProfileAvatarLink, RelativeTime, UserAvatar } from "@/shared/components/ui";
import type { ProjectActivityItem } from "@/shared/lib/api";

/** Last 10 SharedAudit events for this project (doc edits, member changes, ...), from the overview payload. */
export function ActivityFeed({ items }: { items: ProjectActivityItem[] }) {
  return (
    <Panel title="Recent activity">
      {items.length === 0 ? (
        <p className="px-5 pb-5 text-xs text-muted">No activity yet.</p>
      ) : (
        <ul className="divide-y divide-asquare-border">
          {items.map((item) => (
            <li key={item.id} className="flex items-start gap-3 px-5 py-3">
              {item.actor ? (
                <ProfileAvatarLink employeeId={item.actor.employeeId}>
                  <UserAvatar
                    name={item.actor.name}
                    employeeId={item.actor.employeeId}
                    size="xs"
                    showStatus={false}
                  />
                </ProfileAvatarLink>
              ) : (
                <span
                  aria-hidden
                  className="mt-0.5 size-6 shrink-0 rounded-full bg-asquare-muted"
                />
              )}
              <div className="min-w-0 flex-1">
                <p className="text-xs text-primary">{item.summary}</p>
                <RelativeTime
                  iso={item.occurredAt}
                  className="text-[11px] text-subtle"
                />
              </div>
            </li>
          ))}
        </ul>
      )}
    </Panel>
  );
}
