import Link from "next/link";
import type { ReactNode } from "react";
import { PortalNav } from "./components/PortalNav";

/**
 * Page header for the Employment Portal routes. They render inside the main workspace layout (sidebar, topbar,
 * footer), so this is only the title block; the layout supplies the page frame and padding.
 */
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
  /** Only for pages below the portal index: a link back up. */
  backHref?: string;
  backLabel?: string;
  children: ReactNode;
}) {
  return (
    <div className="space-y-6">
      <PortalNav />
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          {backHref ? (
            <Link
              href={backHref}
              className="text-xs font-semibold text-muted hover:underline"
            >
              ← {backLabel}
            </Link>
          ) : null}
          <h1
            className={`${backHref ? "mt-2 " : ""}text-2xl font-semibold tracking-tight`}
          >
            {title}
          </h1>
          {sub ? <p className="mt-1 text-sm text-muted">{sub}</p> : null}
        </div>
        {action}
      </div>
      {children}
    </div>
  );
}
