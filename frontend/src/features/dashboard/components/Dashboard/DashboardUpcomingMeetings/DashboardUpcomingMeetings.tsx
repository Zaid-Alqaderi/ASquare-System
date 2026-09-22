import { MEETINGS } from "@/features/work";
import { Panel, PanelLink } from "@/shared/components/ui";
import { DASHBOARD_MEETING_LIMIT } from "@/features/dashboard/config";
import { DASHBOARD_CONTENT } from "@/features/dashboard/content";
import { DashboardMeetingRow } from "./DashboardMeetingRow";

export default function DashboardUpcomingMeetings() {
  const { title, action, href } = DASHBOARD_CONTENT.meetings;

  return (
    <Panel title={title} action={<PanelLink href={href}>{action}</PanelLink>}>
      <ul className="divide-y divide-asquare-border border-t border-asquare-border px-5">
        {MEETINGS.slice(0, DASHBOARD_MEETING_LIMIT).map((meeting) => (
          <DashboardMeetingRow key={meeting.id} meeting={meeting} />
        ))}
      </ul>
    </Panel>
  );
}
