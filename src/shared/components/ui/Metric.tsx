

export function Metric({
  label,
  value,
  delta,
}: {
  label: string;
  value: string;
  delta: string;
}) {
  return (
    <div className="rounded-xl border border-asquare-border bg-asquare-panel p-5 shadow-card">
      <p className="text-xs font-medium text-subtle">{label}</p>
      <div className="mt-3 flex items-end justify-between">
        <b className="text-2xl tracking-tight">{value}</b>
        <span className="text-xs text-asquare-primary">{delta}</span>
      </div>
    </div>
  );
}