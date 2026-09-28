"use client";

import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import { Panel } from "@/shared/components/ui";
import type { ProjectBoardColumnSummary } from "@/shared/lib/api";

/** Five column chips with live task counts; clicking one jumps straight to the Board tab. */
export function BoardSummary({
  columns,
}: {
  columns: ProjectBoardColumnSummary[];
}) {
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const boardHref = (() => {
    const params = new URLSearchParams(searchParams.toString());
    params.set("tab", "board");
    return `${pathname}?${params.toString()}`;
  })();

  return (
    <Panel title="Board">
      <div className="grid grid-cols-1 gap-2 px-5 pb-5 sm:grid-cols-2">
        {[...columns]
          .sort((a, b) => a.order - b.order)
          .map((column) => (
            <Link
              key={column.id}
              href={boardHref}
              className="flex items-center justify-between rounded-lg border border-asquare-border bg-asquare-muted/40 px-3 py-2.5 text-xs font-semibold text-primary transition-colors duration-200 hover:border-asquare-primary hover:bg-asquare-primary/10"
            >
              <span className="truncate">{column.name}</span>
              <span className="ml-2 shrink-0 rounded-full bg-asquare-panel px-2 py-0.5 text-[11px] text-muted">
                {column.taskCount}
              </span>
            </Link>
          ))}
      </div>
    </Panel>
  );
}
