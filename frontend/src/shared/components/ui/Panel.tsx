import { ReactNode } from "react";

export function Panel({
  title,
  action,
  children,
  sub,
}: {
  title: ReactNode;
  action?: ReactNode;
  children: ReactNode;
  sub?: string;
}) {
  return (
    <section className="overflow-hidden rounded-xl border border-asquare-border bg-asquare-panel shadow-card">
      <div className="flex flex-wrap items-start justify-between gap-3 px-4 py-4 sm:px-5">
        <div className="min-w-0 flex-1">
          <h2 className="font-semibold text-primary">{title}</h2>
          {sub && <p className="mt-1 text-xs text-muted">{sub}</p>}
        </div>
        {action}
      </div>
      {children}
    </section>
  );
}
