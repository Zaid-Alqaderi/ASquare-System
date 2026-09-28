"use client";

import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import { Panel, RelativeTime } from "@/shared/components/ui";

export interface RecentListRow {
  id: string;
  title: string;
  updatedAt: string;
  byline: string | null;
}

/** Shared shape for the Overview tab's "recent docs" / "recent files" cards: last 5, row click jumps to the full tab. */
export function RecentList({
  title,
  tab,
  rows,
  emptyLabel,
}: {
  title: string;
  tab: string;
  rows: RecentListRow[];
  emptyLabel: string;
}) {
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const href = (() => {
    const params = new URLSearchParams(searchParams.toString());
    params.set("tab", tab);
    return `${pathname}?${params.toString()}`;
  })();

  return (
    <Panel title={title}>
      {rows.length === 0 ? (
        <p className="px-5 pb-5 text-xs text-muted">{emptyLabel}</p>
      ) : (
        <ul className="divide-y divide-asquare-border">
          {rows.map((row) => (
            <li key={row.id}>
              <Link
                href={href}
                className="flex items-center justify-between gap-3 px-5 py-3 text-xs transition-colors duration-200 hover:bg-asquare-primary/5"
              >
                <div className="min-w-0">
                  <p className="truncate font-medium text-primary">
                    {row.title}
                  </p>
                  {row.byline && (
                    <p className="truncate text-[11px] text-subtle">
                      {row.byline}
                    </p>
                  )}
                </div>
                <RelativeTime
                  iso={row.updatedAt}
                  className="shrink-0 text-[11px] text-subtle"
                />
              </Link>
            </li>
          ))}
        </ul>
      )}
    </Panel>
  );
}
