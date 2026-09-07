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
      <div className="flex items-center justify-between px-5 py-4">
        <div>
          <h2 className="font-semibold text-primary">{title}</h2>
          {sub && <p className="mt-1 text-xs text-muted">{sub}</p>}
        </div>
        {action}
      </div>
      {children}
    </section>
  );
}
