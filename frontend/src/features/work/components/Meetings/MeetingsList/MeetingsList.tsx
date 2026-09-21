import type { Meeting } from "@/features/work/types";
import { MeetingRow } from "./MeetingRow";

interface MeetingsListProps {
  meetings: Meeting[];
}

export default function MeetingsList({ meetings }: MeetingsListProps) {
  return (
    <>
      {meetings.map((meeting) => (
        <MeetingRow key={meeting.id} meeting={meeting} />
      ))}
    </>
  );
}
