interface StatProps {
  label: string;
  value: string;
}

export default function Stat({ label, value }: StatProps) {
  return (
    <div className="rounded-xl border border-asquare-border bg-asquare-panel p-4 shadow-card">
      <p className="text-xs text-muted">{label}</p>
      <p className="mt-2 text-2xl font-semibold">{value}</p>
    </div>
  );
}
