interface MonthCalendarProps {
  month: string;
}

export function MonthCalendar({ month }: MonthCalendarProps) {
  return <span>{month}</span>;
}
