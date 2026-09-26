import Calendar from "@/features/calendar/components/Calendar";

// Meetings are calendar entries (department, client, on-site); their discussion points, decisions and action items
// are the entry's meeting-details sub-resource, opened from the entry.
export default function Meetings() {
  return <Calendar initialFilter="DepartmentMeetings" initialView="list" />;
}
