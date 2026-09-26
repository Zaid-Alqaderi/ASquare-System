"use client";

import { useEffect, useState, type ButtonHTMLAttributes, type ReactNode } from "react";
import { FiUsers } from "react-icons/fi";
import type { ChatConnectionStatus } from "../../lib/chat-connection";
import { initialsOf } from "../../lib/chat-format";

/** A stable colour per person so a thread is easy to scan. Works on both themes (white text on a mid-tone). */
function hueFor(seed: string): number {
  let hash = 0;
  for (let i = 0; i < seed.length; i += 1) hash = (hash * 31 + seed.charCodeAt(i)) >>> 0;
  return hash % 360;
}

const SIZES = {
  xs: "h-6 w-6 text-[9px]",
  sm: "h-8 w-8 text-[11px]",
  md: "h-10 w-10 text-xs",
  lg: "h-14 w-14 text-base",
} as const;

export function ChatAvatar({
  name,
  seed,
  group = false,
  size = "md",
  className = "",
}: {
  name: string;
  seed?: string;
  group?: boolean;
  size?: keyof typeof SIZES;
  className?: string;
}) {
  const hue = hueFor(seed ?? name);
  return (
    <span
      role="img"
      aria-label={name}
      title={name}
      className={`inline-flex shrink-0 select-none items-center justify-center rounded-full font-semibold text-white ${SIZES[size]} ${className}`}
      style={{ background: `hsl(${hue} 52% 40%)` }}
    >
      {group ? <FiUsers aria-hidden className="h-[45%] w-[45%]" /> : initialsOf(name)}
    </span>
  );
}

export function IconButton({
  label,
  children,
  className = "",
  ...rest
}: { label: string; children: ReactNode } & ButtonHTMLAttributes<HTMLButtonElement>) {
  return (
    <button
      type="button"
      aria-label={label}
      title={label}
      className={`inline-flex h-8 w-8 items-center justify-center rounded-lg text-muted transition hover:bg-asquare-muted hover:text-primary focus-visible:outline focus-visible:outline-2 focus-visible:outline-asquare-primary disabled:cursor-not-allowed disabled:opacity-40 ${className}`}
      {...rest}
    >
      {children}
    </button>
  );
}

export function Spinner({ className = "h-4 w-4" }: { className?: string }) {
  return (
    <span
      role="status"
      aria-label="Loading"
      className={`inline-block animate-spin rounded-full border-2 border-current border-t-transparent ${className}`}
    />
  );
}

export function RoleBadge({ role }: { role: "Owner" | "Administrator" | "Member" }) {
  if (role === "Member") return null;
  return (
    <span
      className={`rounded-full px-2 py-0.5 text-[10px] font-semibold ${
        role === "Owner" ? "bg-asquare-primary text-on-primary" : "bg-asquare-muted text-primary"
      }`}
    >
      {role === "Administrator" ? "Admin" : role}
    </span>
  );
}

const STATUS_COPY: Record<ChatConnectionStatus, { label: string; dot: string; text: string }> = {
  idle: { label: "Not connected", dot: "bg-subtle", text: "text-muted" },
  connecting: { label: "Connecting…", dot: "bg-asquare-warning animate-pulse", text: "text-asquare-warning" },
  connected: { label: "Live", dot: "bg-asquare-success", text: "text-muted" },
  reconnecting: { label: "Reconnecting…", dot: "bg-asquare-warning animate-pulse", text: "text-asquare-warning" },
  offline: { label: "Offline: messages will send when you are back", dot: "bg-asquare-destructive", text: "text-asquare-destructive" },
  unauthorized: { label: "Signed out", dot: "bg-asquare-destructive", text: "text-asquare-destructive" },
};

/**
 * Connection indicator. A brief drop (for example the routine reconnect when the session token rotates) is not worth
 * flashing a warning for, so anything other than "Live" only shows after it has lasted a moment.
 */
export function ConnectionBadge({ status }: { status: ChatConnectionStatus }) {
  const [shown, setShown] = useState(status);
  useEffect(() => {
    if (status === "connected") {
      setShown(status);
      return;
    }
    const timer = window.setTimeout(() => setShown(status), 1500);
    return () => window.clearTimeout(timer);
  }, [status]);
  const copy = STATUS_COPY[shown];
  return (
    <span
      role="status"
      aria-live="polite"
      data-testid="chat-connection"
      data-status={shown}
      className={`inline-flex items-center gap-1.5 text-[11px] font-medium ${copy.text}`}
    >
      <span aria-hidden className={`h-2 w-2 rounded-full ${copy.dot}`} />
      {copy.label}
    </span>
  );
}

/** Theme-aware dialog (the shared Modal is light-only). */
export function ChatDialog({
  title,
  onClose,
  children,
  widthClass = "max-w-md",
}: {
  title: ReactNode;
  onClose: () => void;
  children: ReactNode;
  widthClass?: string;
}) {
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onClose]);

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4 backdrop-blur-sm"
      role="dialog"
      aria-modal="true"
      onMouseDown={(event) => {
        if (event.target === event.currentTarget) onClose();
      }}
    >
      <div className={`flex max-h-[88vh] w-full flex-col rounded-2xl border border-asquare-border bg-asquare-panel text-primary shadow-card ${widthClass}`}>
        <div className="flex items-center justify-between border-b border-asquare-border px-5 py-4">
          <h3 className="text-base font-semibold">{title}</h3>
          <IconButton label="Close" onClick={onClose}>
            <span aria-hidden className="text-lg leading-none">×</span>
          </IconButton>
        </div>
        <div className="min-h-0 flex-1 overflow-y-auto">{children}</div>
      </div>
    </div>
  );
}

export const inputClass =
  "w-full rounded-lg border border-asquare-input bg-asquare-bg px-3 py-2 text-sm text-primary outline-none placeholder:text-subtle focus:border-asquare-primary focus:ring-1 focus:ring-asquare-primary";

export const primaryButtonClass =
  "inline-flex items-center justify-center gap-2 rounded-lg bg-asquare-primary px-4 py-2 text-sm font-semibold text-on-primary transition hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-50";

export const secondaryButtonClass =
  "inline-flex items-center justify-center gap-2 rounded-lg border border-asquare-border px-3 py-2 text-sm font-medium text-primary transition hover:bg-asquare-muted disabled:cursor-not-allowed disabled:opacity-50";
