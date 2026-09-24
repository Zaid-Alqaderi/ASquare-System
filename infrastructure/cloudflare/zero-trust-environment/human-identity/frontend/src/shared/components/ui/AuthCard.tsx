import type { ReactNode } from "react";

interface AuthCardProps {
  title: string;
  description?: string;
  children: ReactNode;
  footer?: ReactNode;
}

export function AuthCard({
  title,
  description,
  children,
  footer,
}: AuthCardProps) {
  return (
    <section
      className="rounded-xl border border-asquare-border bg-asquare-panel p-8 shadow-card md:p-9"
      aria-labelledby="auth-card-title"
    >
      <header className="mb-6">
        <p className="mb-3 font-heading text-sm font-semibold uppercase tracking-wide text-asquare-primary">
          A Square
        </p>
        <h1
          id="auth-card-title"
          className="m-0 font-heading text-[1.75rem] font-semibold leading-tight text-primary"
        >
          {title}
        </h1>
        {description && (
          <p className="mt-3 text-[0.975rem] text-muted">{description}</p>
        )}
      </header>
      <div>{children}</div>
      {footer && (
        <footer className="mt-6 border-t border-asquare-border pt-5 text-[0.975rem] text-muted">
          {footer}
        </footer>
      )}
    </section>
  );
}
