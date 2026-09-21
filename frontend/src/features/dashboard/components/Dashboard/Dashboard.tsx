import { DashboardAttentionTasks } from "./DashboardAttentionTasks";
import { DashboardDepartments } from "./DashboardDepartments";
import { DashboardMetrics } from "./DashboardMetrics";
import { DashboardUpcomingMeetings } from "./DashboardUpcomingMeetings";

export default function Dashboard() {
  return (
    <div className="space-y-6">
      <DashboardMetrics />
      <div className="grid gap-6 xl:grid-cols-[1.45fr_1fr]">
        <DashboardAttentionTasks />
        <DashboardUpcomingMeetings />
      </div>
      <DashboardDepartments />
    </div>
  );
}
