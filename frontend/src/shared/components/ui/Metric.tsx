import type { ReactNode } from "react";

export function Metric({
  label,
  value,
  delta,
  icon,
}: {
  label: string;
  value: string;
  delta: string;
  icon?: ReactNode;
}) {
  return (
    <div className="rounded-xl border border-asquare-border bg-asquare-panel p-5 shadow-card transition-colors duration-200 hover:border-asquare-border-strong">
      <div className="flex items-start justify-between gap-3">
        <p className="text-xs font-medium text-muted">{label}</p>
        {icon && (
          <span
            aria-hidden
            className="grid h-9 w-9 shrink-0 place-items-center rounded-lg bg-asquare-muted text-lg text-asquare-primary"
          >
            {icon}
          </span>
        )}
      </div>
      <b className="mt-3 block text-3xl font-semibold tracking-tight tabular-nums">
        {value}
      </b>
      <p className="mt-2 text-xs font-medium text-asquare-primary">{delta}</p>
    </div>
  );
}
