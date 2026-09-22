import { PageTitle, Panel } from "@/shared/components/ui";
import { MEETINGS_CONTENT } from "@/features/work/content";
import { MEETINGS } from "@/features/work/data";
import { MeetingsFilters } from "./MeetingsFilters";
import { MeetingsList } from "./MeetingsList";

export default function Meetings() {
  return (
    <Panel
      title={<PageTitle page="meetings">{MEETINGS_CONTENT.title}</PageTitle>}
      sub={MEETINGS_CONTENT.sub}
    >
      <div className="p-5">
        <MeetingsFilters />
        <MeetingsList meetings={MEETINGS} />
      </div>
    </Panel>
  );
}
