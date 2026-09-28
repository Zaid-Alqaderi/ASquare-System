"use client";

import { Suspense } from "react";
import { Notice } from "@/shared/components/data-panels/Notice";
import { useProjectOverview } from "../../hooks";
import { BoardTab } from "../BoardTab/BoardTab";
import { CalendarTab } from "../CalendarTab/CalendarTab";
import { ChatTab } from "../ChatTab/ChatTab";
import { DocsTab } from "../DocsTab/DocsTab";
import { FilesTab } from "../FilesTab/FilesTab";
import { MembersTab } from "../MembersTab/MembersTab";
import { OverviewTab } from "../OverviewTab/OverviewTab";
import { ProjectHeader } from "../ProjectHeader/ProjectHeader";
import { ProjectTabs } from "../ProjectTabs/ProjectTabs";

function ProjectPageSkeleton() {
  return (
    <div className="space-y-6" aria-hidden>
      <div className="h-16 animate-pulse rounded-xl border border-asquare-border bg-asquare-muted/40" />
      <div className="h-10 w-full max-w-2xl animate-pulse rounded-lg bg-asquare-muted/40" />
      <div className="grid grid-cols-1 gap-4 lg:grid-cols-3">
        {Array.from({ length: 3 }).map((_, index) => (
          <div
            key={index}
            className="h-48 animate-pulse rounded-xl border border-asquare-border bg-asquare-muted/40"
          />
        ))}
      </div>
    </div>
  );
}

/** The project viewing page: sticky header + Overview/Board/Docs/Files/Chat/Members tabs, tab state in the URL. */
export function ProjectPage({ projectId }: { projectId: string }) {
  const { overview, notFound, loading, error, reload, patch } =
    useProjectOverview(projectId);

  if (loading) return <ProjectPageSkeleton />;

  if (notFound) {
    return (
      <Notice tone="warning">
        This project does not exist or is not visible to you.
      </Notice>
    );
  }

  if (error || !overview) {
    return (
      <Notice
        tone="error"
        action={
          <button
            type="button"
            onClick={reload}
            className="cursor-pointer text-xs font-semibold underline"
          >
            Retry
          </button>
        }
      >
        {error ?? "This project could not be loaded."}
      </Notice>
    );
  }

  const { canManage } = overview;

  return (
    <div className="space-y-6">
      <ProjectHeader
        overview={overview}
        onRenamed={(name, rowVersion) =>
          patch((current) => ({
            ...current,
            project: { ...current.project, name, rowVersion },
          }))
        }
      />
      <Suspense fallback={<div className="h-10" aria-hidden />}>
        <ProjectTabs
          panels={{
            overview: <OverviewTab overview={overview} />,
            board: <BoardTab projectId={projectId} canManage={canManage} />,
            docs: <DocsTab projectId={projectId} />,
            files: <FilesTab projectId={projectId} />,
            calendar: <CalendarTab projectId={projectId} />,
            chat: <ChatTab projectId={projectId} />,
            members: <MembersTab projectId={projectId} canManage={canManage} />,
          }}
        />
      </Suspense>
    </div>
  );
}
