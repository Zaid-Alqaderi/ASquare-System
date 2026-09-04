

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
    <div className="card p-5">
      <p className="text-xs font-medium text-slate-500">{label}</p>
      <div className="mt-3 flex items-end justify-between">
        <b className="text-2xl tracking-tight">{value}</b>
        <span className="text-xs text-brand-600">{delta}</span>
      </div>
    </div>
  );
}