import { ReactNode } from "react";

export function Panel({
  title,
  action,
  children,
  sub,
}: {
  title: string;
  action?: ReactNode;
  children: ReactNode;
  sub?: string;
}) {
  return (
    <section className="card overflow-hidden">
      <div className="flex items-center justify-between px-5 py-4">
        <div>
          <h2 className="font-semibold text-slate-800">{title}</h2>
          {sub && <p className="mt-1 text-xs text-slate-400">{sub}</p>}
        </div>
        {action}
      </div>
      {children}
    </section>
  );
}
