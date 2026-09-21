import type { ReactNode } from "react";

interface CalendarEventInfoProps {
  icon: ReactNode;
  text: string;
}

export default function CalendarEventInfo({
  icon,
  text,
}: CalendarEventInfoProps) {
  return (
    <li className="flex items-center gap-2.5">
      <span aria-hidden className="text-sm text-subtle">
        {icon}
      </span>
      <span>{text}</span>
    </li>
  );
}
