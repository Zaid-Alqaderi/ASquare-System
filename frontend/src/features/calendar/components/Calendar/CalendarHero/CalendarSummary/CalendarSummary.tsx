interface CalendarSummaryProps {
  label: string;
  value: string;
}

export default function CalendarSummary({
  label,
  value,
}: CalendarSummaryProps) {
  return (
    <div className="rounded-xl border border-white/15 bg-white/10 p-3.5 backdrop-blur">
      <p className="text-xs text-on-primary/75">{label}</p>
      <p className="mt-1 text-xl font-semibold tabular-nums">{value}</p>
    </div>
  );
}
