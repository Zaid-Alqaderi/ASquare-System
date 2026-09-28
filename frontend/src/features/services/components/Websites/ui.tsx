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

/** One titled block of the panel. */
export function Section({
  title,
  sub,
  action,
  children,
}: {
  title: string;
  sub?: string;
  action?: ReactNode;
  children: ReactNode;
}) {
  const headingId = useId();
  return (
    <section
      aria-labelledby={headingId}
      className="overflow-hidden rounded-xl border border-asquare-border bg-asquare-panel shadow-card"
    >
      <div className="flex flex-wrap items-start justify-between gap-3 border-b border-asquare-border px-5 py-4">
        <div className="min-w-0">
          <h2 id={headingId} className="text-sm font-semibold text-primary">
            {title}
          </h2>
          {sub ? (
            <p className="mt-1 max-w-3xl text-xs leading-relaxed text-muted">
              {sub}
            </p>
          ) : null}
        </div>
        {action}
      </div>
      <div className="space-y-5 px-5 py-5">{children}</div>
    </section>
  );
}

export function Field({
  label,
  hint,
  counter,
  children,
}: {
  label: string;
  hint?: string;
  counter?: string;
  children: (id: string) => ReactNode;
}) {
  const id = useId();
  return (
    <div className="grid gap-1.5">
      <div className="flex items-baseline justify-between gap-3">
        <label htmlFor={id} className="text-xs font-semibold text-muted">
          {label}
        </label>
        {counter ? (
          <span className="text-[11px] text-subtle">{counter}</span>
        ) : null}
      </div>
      {children(id)}
      {hint ? (
        <p className="text-[11px] leading-relaxed text-subtle">{hint}</p>
      ) : null}
    </div>
  );
}

/** An on/off switch with its label and explanation. */
export function Toggle({
  label,
  hint,
  warning,
  checked,
  danger = false,
  onChange,
}: {
  label: string;
  hint: string;
  /** Shown while the switch is on. */
  warning?: string;
  checked: boolean;
  /** Draws the "on" state in the destructive colour (for switches that take something offline). */
  danger?: boolean;
  onChange: (next: boolean) => void;
}) {
  const labelId = useId();
  const hintId = useId();
  return (
    <div className="flex items-start justify-between gap-4">
      <div className="min-w-0">
        <p id={labelId} className="text-sm font-medium text-primary">
          {label}
        </p>
        <p id={hintId} className="mt-0.5 text-xs leading-relaxed text-muted">
          {hint}
        </p>
        {checked && warning ? (
          <p
            role="status"
            className="mt-1 text-xs font-semibold text-asquare-destructive"
          >
            {warning}
          </p>
        ) : null}
      </div>
      <button
        type="button"
        role="switch"
        aria-checked={checked}
        aria-labelledby={labelId}
        aria-describedby={hintId}
        onClick={() => onChange(!checked)}
        className={`relative mt-0.5 inline-flex h-6 w-11 shrink-0 cursor-pointer items-center rounded-full transition focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-asquare-primary ${
          checked
            ? danger
              ? "bg-asquare-destructive"
              : "bg-asquare-primary"
            : "bg-asquare-border-strong/60"
        }`}
      >
        <span
          aria-hidden
          className={`inline-block h-5 w-5 rounded-full bg-white shadow transition-transform ${
            checked ? "translate-x-[22px]" : "translate-x-0.5"
          }`}
        />
      </button>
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
