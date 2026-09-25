import Link from "next/link";
import type { ReactNode } from "react";

/** Page frame for the Employment Portal routes (they render outside the mock Workspace shell). */
export function PortalShell({
  title,
  sub,
  action,
  backHref,
  backLabel,
  children,
}: {
  title: string;
  sub?: string;
  action?: ReactNode;
  backHref: string;
  backLabel: string;
  children: ReactNode;
}) {
  return (
    <div className="min-h-screen bg-asquare-bg text-primary">
      <div className="mx-auto max-w-[1200px] space-y-6 p-4 md:p-8">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <Link href={backHref} className="text-xs font-semibold text-muted hover:underline">
              ← {backLabel}
            </Link>
            <h1 className="mt-2 text-2xl font-semibold tracking-tight">{title}</h1>
            {sub ? <p className="mt-1 text-sm text-muted">{sub}</p> : null}
          </div>
          {action}
        </div>
        {children}
      </div>
    </div>
  );
}
