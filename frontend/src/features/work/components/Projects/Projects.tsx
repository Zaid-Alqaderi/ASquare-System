import Calendar from "@/features/calendar/components/Calendar";

// There is no separate Projects resource: a project is a calendar entry with entryType "Project".
export default function Projects() {
  return <Calendar initialFilter="Projects" initialView="list" />;
}
