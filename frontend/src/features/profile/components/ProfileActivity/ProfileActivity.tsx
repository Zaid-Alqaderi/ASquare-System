"use client";

import { Notice } from "@/shared/components/data-panels/Notice";
import { Panel } from "@/shared/components/ui";
import { formatInstant } from "@/shared/components/data-panels/format";
import { PROFILE_CONTENT } from "../../content";
import { useProfileActivity } from "../../hooks";
import { activityLabel, relativeTime } from "../../utils";

/** The signed-in person's own recent actions, newest first. */
export default function ProfileActivity() {
  const copy = PROFILE_CONTENT.activity;
  const feed = useProfileActivity();
  const now = new Date();

  return (
    <Panel title={copy.title}>
      <div className="space-y-3 px-5 pb-5">
        {feed.error && (
          <Notice
            tone="error"
            action={
              <button
                type="button"
                onClick={feed.retry}
                className="font-semibold underline"
              >
                {PROFILE_CONTENT.status.retry}
              </button>
            }
          >
            {feed.error}
          </Notice>
        )}

        {feed.items.length === 0 ? (
          !feed.error && (
            <p className="rounded-lg bg-asquare-muted/50 px-3 py-6 text-center text-xs text-muted">
              {feed.loading ? PROFILE_CONTENT.status.loading : copy.empty}
            </p>
          )
        ) : (
          <ul className="divide-y divide-asquare-border rounded-lg border border-asquare-border">
            {feed.items.map((item) => (
              <li
                key={item.id}
                className="flex items-center justify-between gap-3 px-3 py-2.5"
              >
                <span className="min-w-0 truncate text-sm font-medium">
                  {activityLabel(item.actionCode)}
                </span>
                <time
                  dateTime={item.occurredAt}
                  title={formatInstant(item.occurredAt)}
                  className="shrink-0 text-xs text-muted"
                >
                  {relativeTime(item.occurredAt, now)}
                </time>
              </li>
            ))}
          </ul>
        )}

        {feed.hasMore && (
          <div className="text-center">
            <button
              type="button"
              onClick={feed.loadMore}
              disabled={feed.loading}
              className="rounded-lg border border-asquare-border px-3 py-1.5 text-xs font-semibold transition-colors hover:bg-asquare-muted disabled:cursor-wait disabled:opacity-60"
            >
              {feed.loading ? copy.loadingMore : copy.loadMore}
            </button>
          </div>
        )}
      </div>
    </Panel>
  );
}
