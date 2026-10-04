"use client";

import { useEffect, useId, type ReactNode } from "react";

export const inputClass =
  "w-full rounded-lg border border-asquare-border bg-asquare-panel px-3 py-2 text-sm font-normal text-primary placeholder:text-subtle focus:border-asquare-primary focus:outline-none focus:ring-1 focus:ring-asquare-primary disabled:opacity-60";

export const primaryButtonClass =
  "inline-flex items-center justify-center gap-2 rounded-lg bg-asquare-secondary px-4 py-2 text-xs font-semibold text-on-primary transition hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-50";

export const secondaryButtonClass =
  "inline-flex items-center justify-center gap-2 rounded-lg border border-asquare-border px-4 py-2 text-xs font-semibold text-primary transition hover:bg-asquare-muted disabled:cursor-not-allowed disabled:opacity-50";

export const dangerButtonClass =
  "inline-flex items-center justify-center gap-2 rounded-lg bg-asquare-destructive px-4 py-2 text-xs font-semibold text-on-primary transition hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-50";

export function Field({
  label,
  hint,
  children,
}: {
  label: string;
  hint?: string;
  children: (id: string) => ReactNode;
}) {
  const id = useId();
  return (
    <div className="grid gap-1.5">
      <label htmlFor={id} className="text-xs font-semibold text-muted">
        {label}
      </label>
      {children(id)}
      {hint ? (
        <p className="text-[11px] leading-relaxed text-subtle">{hint}</p>
      ) : null}
    </div>
  );
}

export function Modal({
  title,
  description,
  onClose,
  dismissible = true,
  children,
}: {
  title: string;
  description?: string;
  onClose: () => void;
  /** False for a dialog that must be answered with its own buttons (Escape and the backdrop do nothing). */
  dismissible?: boolean;
  children: ReactNode;
}) {
  useEffect(() => {
    if (!dismissible) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [dismissible, onClose]);

  return (
    <div
      className="fixed inset-0 z-50 flex items-start justify-center overflow-y-auto bg-black/40 p-4"
      role="dialog"
      aria-modal="true"
      aria-label={title}
      onMouseDown={(event) => {
        if (dismissible && event.target === event.currentTarget) onClose();
      }}
    >
      <div className="my-8 w-full max-w-lg rounded-xl border border-asquare-border bg-asquare-panel p-6 shadow-card">
        <h2 className="text-base font-semibold text-primary">{title}</h2>
        {description ? (
          <p className="mt-1 text-xs leading-relaxed text-muted">
            {description}
          </p>
        ) : null}
        <div className="mt-4">{children}</div>
      </div>
    </div>
  );
}
