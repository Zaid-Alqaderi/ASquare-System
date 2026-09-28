import type { ProjectOverview } from "@/shared/lib/api";
import { ActivityFeed } from "./ActivityFeed";
import { BoardSummary } from "./BoardSummary";
import { MembersCard } from "./MembersCard";
import { MetadataCard } from "./MetadataCard";
import { RecentList } from "./RecentList";

/** 3-column grid on desktop (metadata+members+activity / board summary / recent docs+files), stacked on mobile.
 * Every card reads from the single overview payload — no per-card fetches. */
export function OverviewTab({ overview }: { overview: ProjectOverview }) {
  return (
    <div className="grid grid-cols-1 gap-4 lg:grid-cols-3">
      <div className="space-y-4">
        <MetadataCard project={overview.project} />
        <MembersCard members={overview.members} />
        <ActivityFeed items={overview.recentActivity} />
      </div>

      <div className="space-y-4">
        <BoardSummary columns={overview.boardColumns} />
      </div>

      <div className="space-y-4">
        <RecentList
          title="Recent docs"
          tab="docs"
          emptyLabel="No docs yet."
          rows={overview.recentDocs.map((doc) => ({
            id: doc.id,
            title: doc.title,
            updatedAt: doc.updatedAt,
            byline: doc.updatedBy?.name ?? null,
          }))}
        />
        <RecentList
          title="Recent files"
          tab="files"
          emptyLabel="No files yet."
          rows={overview.recentFiles.map((file) => ({
            id: file.id,
            title: file.displayName,
            updatedAt: file.updatedAt,
            byline: file.uploadedBy?.name ?? null,
          }))}
        />
      </div>
    </div>
  );
}
