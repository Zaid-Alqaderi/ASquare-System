"use client";

import { Notice } from "@/shared/components/data-panels/Notice";
import { DASHBOARD_CONTENT } from "@/features/dashboard/content";
import { useDashboardData } from "@/features/dashboard/hooks";
import { DashboardAttentionTasks } from "./DashboardAttentionTasks";
import { DashboardMetrics } from "./DashboardMetrics";
import { DashboardUpcomingMeetings } from "./DashboardUpcomingMeetings";
import { DashboardPersonalWorkspaces } from "./DashboardPersonalWorkspaces";

export default function Dashboard() {
  const data = useDashboardData();
  const { tasksError, projectsError, calendarError } =
    DASHBOARD_CONTENT.status;
  const retryButton = (
    <button
      type="button"
      onClick={data.reload}
      className="font-semibold underline"
    >
      {DASHBOARD_CONTENT.status.retry}
    </button>
  );

  return (
    <div className="space-y-6">
      {(data.tasksFailed || data.projectsFailed || data.calendarFailed) && (
        <div className="space-y-2">
          {data.tasksFailed && (
            <Notice tone="error" action={retryButton}>
              {tasksError}
            </Notice>
          )}
          {data.projectsFailed && (
            <Notice tone="error" action={retryButton}>
              {projectsError}
            </Notice>
          )}
          {data.calendarFailed && (
            <Notice tone="error" action={retryButton}>
              {calendarError}
            </Notice>
          )}
        </div>
      )}
      <DashboardMetrics metrics={data.metrics} loading={data.loading} />
      <DashboardPersonalWorkspaces />
      <div className="grid gap-6 xl:grid-cols-[1.45fr_1fr] 2xl:gap-8">
        <DashboardAttentionTasks
          tasks={data.attentionTasks}
          nameOf={data.nameOf}
          loading={data.loading}
        />
        <DashboardUpcomingMeetings
          meetings={data.upcomingMeetings}
          attendees={data.attendees}
          loading={data.loading}
        />
      </div>
    </div>
  );
}
