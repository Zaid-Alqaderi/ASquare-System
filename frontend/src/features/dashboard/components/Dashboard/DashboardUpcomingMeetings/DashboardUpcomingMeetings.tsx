import type { CalendarEntryListItem } from "@/shared/lib/api";
import { Panel, PanelLink } from "@/shared/components/ui";
import { DASHBOARD_CONTENT } from "@/features/dashboard/content";
import { DashboardMeetingRow } from "./DashboardMeetingRow";

interface DashboardUpcomingMeetingsProps {
  meetings: CalendarEntryListItem[];
  attendees: Record<string, number>;
  loading: boolean;
}

export default function DashboardUpcomingMeetings({
  meetings,
  attendees,
  loading,
}: DashboardUpcomingMeetingsProps) {
  const { title, action, href, empty } = DASHBOARD_CONTENT.meetings;

  return (
    <Panel title={title} action={<PanelLink href={href}>{action}</PanelLink>}>
      {meetings.length === 0 ? (
        <p className="border-t border-asquare-border px-5 py-6 text-center text-xs text-muted">
          {loading ? DASHBOARD_CONTENT.status.loading : empty}
        </p>
      ) : (
        <ul className="divide-y divide-asquare-border border-t border-asquare-border px-5">
          {meetings.map((meeting) => (
            <DashboardMeetingRow
              key={meeting.id}
              meeting={meeting}
              attendees={attendees[meeting.id]}
            />
          ))}
        </ul>
      )}
    </Panel>
  );
}
