"use client";

interface ForbiddenPageProps {
  title?: string;
  message?: string;
}

/** Shown when the signed-in user opens a page their role cannot use. */
export function ForbiddenPage({
  title = "Forbidden",
  message = "You do not have permission to open this page.",
}: ForbiddenPageProps) {
  return (
    <div
      role="alert"
      className="rounded-xl border border-asquare-border bg-asquare-panel p-8"
      data-testid="forbidden-page"
    >
      <p className="text-xs font-semibold uppercase tracking-[.18em] text-asquare-destructive">
        403
      </p>
      <h1 className="mt-2 text-xl font-semibold text-primary">{title}</h1>
      <p className="mt-2 max-w-xl text-sm text-muted">{message}</p>
    </div>
  );
}

export default ForbiddenPage;
