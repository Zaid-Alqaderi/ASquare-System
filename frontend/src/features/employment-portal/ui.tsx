"use client";

import { useEffect, type ReactNode } from "react";
import type { EmploymentStatus } from "@/shared/lib/api";

export const inputClass =
  "w-full rounded-lg border border-asquare-border bg-asquare-panel px-3 py-2 text-sm font-normal text-primary disabled:opacity-60";

export const primaryButtonClass =
  "rounded-lg bg-asquare-secondary px-4 py-2 text-xs font-semibold text-on-primary disabled:cursor-not-allowed disabled:opacity-50";

export const secondaryButtonClass =
  "rounded-lg border border-asquare-border px-4 py-2 text-xs font-semibold text-primary disabled:cursor-not-allowed disabled:opacity-50";

export const dangerButtonClass =
  "rounded-lg bg-asquare-destructive px-4 py-2 text-xs font-semibold text-on-primary disabled:cursor-not-allowed disabled:opacity-50";

export function Field({
  label,
  hint,
  children,
}: {
  label: string;
  hint?: string;
  children: ReactNode;
}) {
  return (
    <label className="grid gap-1 text-xs font-semibold text-muted">
      {label}
      {children}
      {hint ? (
        <span className="text-[11px] font-normal text-subtle">{hint}</span>
      ) : null}
    </label>
  );
}

export function Modal({
  title,
  description,
  onClose,
  wide = false,
  children,
}: {
  title: string;
  description?: string;
  onClose: () => void;
  /** Room for permission pickers and multi-step forms. */
  wide?: boolean;
  children: ReactNode;
}) {
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        onClose();
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onClose]);

  return (
    <div
      className="fixed inset-0 z-50 flex items-start justify-center overflow-y-auto bg-black/40 p-4"
      role="dialog"
      aria-modal="true"
      aria-label={title}
    >
      <div className={`my-8 w-full ${wide ? "max-w-3xl" : "max-w-xl"} rounded-xl border border-asquare-border bg-asquare-panel p-6 shadow-card`}
      >
        <h2 className="text-base font-semibold text-primary">{title}</h2>
        {description ? (
          <p className="mt-1 text-xs text-muted">{description}</p>
        ) : null}
        <div className="mt-4">{children}</div>
      </div>
    </div>
  );
}

export function statusTone(status: EmploymentStatus) {
  if (status === "Active") return "teal" as const;
  if (status === "PendingOnboarding") return "amber" as const;
  return "red" as const;
}

export function statusLabel(status: EmploymentStatus) {
  return status === "PendingOnboarding" ? "Pending onboarding" : status;
}

export function formatDateTime(value: string | null) {
  if (!value) {
    return "—";
  }
  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleString();
}
