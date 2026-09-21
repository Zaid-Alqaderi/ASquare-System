import { Badge, PageIcon } from "@/shared/components/ui";
import { getDepartmentName } from "@/shared/helpers/department.helpers";
import { statusTone } from "@/shared/helpers/status-tone.helpers";
import type { Meeting } from "@/features/work/types";

interface MeetingRowProps {
  meeting: Meeting;
}

export default function MeetingRow({ meeting }: MeetingRowProps) {
  return (
    <div className="mb-3 flex flex-wrap items-center gap-4 rounded-lg border border-asquare-border p-4">
      <div className="w-20 text-sm font-semibold text-asquare-primary">
        {meeting.date}
      </div>
      <div className="min-w-[220px] flex-1">
        <p className="font-medium">{meeting.title}</p>
        <p className="mt-1 text-xs text-subtle">
          {meeting.type} · {meeting.time} · {meeting.attendees} participants
        </p>
      </div>
      <span className="text-xs text-muted">
        <PageIcon page={meeting.department} className="mr-2 text-sm" />
        {getDepartmentName(meeting.department)} Department
      </span>
      <Badge tone={statusTone(meeting.status)}>{meeting.status}</Badge>
    </div>
  );
}
