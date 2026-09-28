"use client";

import { Notice } from "@/shared/components/data-panels/Notice";
import { RelativeTime } from "@/shared/components/ui";
import { useProjectDocs } from "../../hooks";

export function DocsTab({ projectId }: { projectId: string }) {
  const { items, loading, error } = useProjectDocs(projectId);

  if (loading) {
    return (
      <div className="space-y-2" aria-hidden>
        {Array.from({ length: 4 }).map((_, index) => (
          <div
            key={index}
            className="h-14 animate-pulse rounded-xl border border-asquare-border bg-asquare-muted/40"
          />
        ))}
      </div>
    );
  }

  if (error) return <Notice tone="error">{error}</Notice>;

  if (items.length === 0) {
    return (
      <p className="rounded-xl border border-dashed border-asquare-border px-4 py-10 text-center text-xs text-subtle">
        No docs yet.
      </p>
    );
  }

  return (
    <ul className="divide-y divide-asquare-border rounded-xl border border-asquare-border bg-asquare-panel shadow-card">
      {items.map((doc) => (
        <li key={doc.id} className="flex items-center justify-between gap-3 px-4 py-3 text-xs">
          <div className="min-w-0">
            <p className="truncate font-semibold text-primary">{doc.title}</p>
            {doc.updatedBy && (
              <p className="truncate text-[11px] text-subtle">
                by {doc.updatedBy.name}
              </p>
            )}
          </div>
          <RelativeTime iso={doc.updatedAt} className="shrink-0 text-[11px] text-subtle" />
        </li>
      ))}
    </ul>
  );
}
