import { Panel } from "@/shared/components/ui";
import { PROFILE_CONTENT } from "../../content";
import type { ProfileSummary } from "../../hooks";
import { ProfileProjects } from "../ProfileProjects";
import { ProfileTasks } from "../ProfileTasks";

interface ProfileOverviewProps {
  summary: ProfileSummary | null;
  loading: boolean;
}

/** The sidebar's two quick lists, side by side. */
export default function ProfileOverview({
  summary,
  loading,
}: ProfileOverviewProps) {
  return (
    <div className="grid gap-6 lg:grid-cols-2">
      <Panel title={PROFILE_CONTENT.tasks.title}>
        <div className="px-5 pb-5">
          <ProfileTasks
            tasks={summary?.tasks.items ?? []}
            loading={loading}
            failed={summary?.tasks.failed ?? false}
          />
        </div>
      </Panel>
      <Panel title={PROFILE_CONTENT.projects.title}>
        <div className="px-5 pb-5">
          <ProfileProjects
            projects={summary?.projects.items ?? []}
            loading={loading}
            failed={summary?.projects.failed ?? false}
          />
        </div>
      </Panel>
    </div>
  );
}
