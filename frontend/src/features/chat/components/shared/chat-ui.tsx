"use client";

import {
  forwardRef,
  useEffect,
  useState,
  type ButtonHTMLAttributes,
  type ReactNode,
} from "react";
import { defaultAvatarImage } from "@/shared/config/avatar-defaults.config";
import { useEmployeeGender } from "@/shared/hooks/useEmployeeGender";
import type { ChatConnectionStatus } from "../../lib/chat-connection";
import { useEmployeeAvatar, useGroupPicture } from "../../hooks/useAvatarImage";
import { FiUsers } from "react-icons/fi";

/** A stable colour per person so a thread is easy to scan. Works on both themes (white text on a mid-tone). */
function hueFor(seed: string): number {
  let hash = 0;
  for (let i = 0; i < seed.length; i += 1)
    hash = (hash * 31 + seed.charCodeAt(i)) >>> 0;
  return hash % 360;
}

const SIZES = {
  xs: "h-6 w-6 text-[9px]",
  sm: "h-8 w-8 text-[11px]",
  md: "h-10 w-10 text-xs",
  lg: "h-14 w-14 text-base",
} as const;

/** Fixed icon sizes — % on SVGs collapses when the wrapper has no explicit box. */
const GROUP_ICON_SIZES = {
  xs: "h-3.5 w-3.5",
  sm: "h-4 w-4",
  md: "h-5 w-5",
  lg: "h-7 w-7",
} as const;

export function ChatAvatar({
  name,
  seed,
  group = false,
  size = "md",
  className = "",
  online,
  employeeId,
  groupPicture,
}: {
  name: string;
  seed?: string;
  group?: boolean;
  size?: keyof typeof SIZES;
  className?: string;
  /** Shows the presence dot: green when true, nothing when false or omitted. */
  online?: boolean;
  /** Shows this employee's real profile picture when they have one (initials otherwise). */
  employeeId?: string;
  /** Shows a group's custom picture when set (falls back to employeeId / initials otherwise). */
  groupPicture?: { conversationId: string; updatedAt: string | null };
}) {
  const hue = hueFor(seed ?? name);
  // When a group has no custom picture, callers pass an employeeId so we show that member's real PFP.
  const personImage = useEmployeeAvatar(employeeId);
  const groupImage = useGroupPicture(
    groupPicture?.conversationId,
    groupPicture?.updatedAt,
  );
  const gender = useEmployeeGender(group ? undefined : employeeId);
  const image = groupPicture ? groupImage : personImage;
  const [failed, setFailed] = useState<string | null>(null);
  useEffect(() => {
    setFailed(null);
  }, [image]);
  const showImage = image !== null && failed !== image;
  const showGroupIcon = group && !employeeId;
  return (
    <span className="relative inline-flex shrink-0">
      <span
        role="img"
        aria-label={online ? `${name}, online` : name}
        title={name}
        className={`relative inline-flex shrink-0 select-none items-center justify-center overflow-hidden rounded-full font-semibold text-white ${SIZES[size]} ${className}`}
        style={{ background: `hsl(${hue} 52% 40%)` }}
      >
        {!showImage && showGroupIcon && (
          <FiUsers aria-hidden className={`shrink-0 ${GROUP_ICON_SIZES[size]}`} />
        )}
        {!showImage && !showGroupIcon && (
          // eslint-disable-next-line @next/next/no-img-element
          <img
            src={defaultAvatarImage(gender)}
            alt=""
            className="absolute inset-0 z-[1] size-full object-cover object-top"
          />
        )}
        {showImage && (
          // eslint-disable-next-line @next/next/no-img-element
          <img
            src={image}
            alt=""
            className="absolute inset-0 z-[1] size-full object-cover object-top"
            onError={() => setFailed(image)}
          />
        )}
      </span>
      {online && (
        <span
          aria-hidden
          data-testid="chat-avatar-online"
          className="absolute -bottom-0.5 -right-0.5 h-3 w-3 rounded-full border-2 border-[var(--asquare-panel)] bg-asquare-success"
        />
      )}
    </span>
  );
}

export const IconButton = forwardRef<
  HTMLButtonElement,
  {
    label: string;
    children: ReactNode;
  } & ButtonHTMLAttributes<HTMLButtonElement>
>(function IconButton({ label, children, className = "", ...rest }, ref) {
  return (
    <button
      ref={ref}
      type="button"
      aria-label={label}
      title={label}
      className={`inline-flex h-8 w-8 items-center justify-center rounded-lg text-muted transition hover:bg-asquare-muted hover:text-primary focus-visible:outline focus-visible:outline-2 focus-visible:outline-asquare-primary disabled:cursor-not-allowed disabled:opacity-40 ${className}`}
      {...rest}
    >
      {children}
    </button>
  );
});

export function Spinner({ className = "h-4 w-4" }: { className?: string }) {
  return (
    <span
      role="status"
      aria-label="Loading"
      className={`inline-block animate-spin rounded-full border-2 border-current border-t-transparent ${className}`}
    />
  );
}

export function RoleBadge({
  role,
}: {
  role: "Owner" | "Administrator" | "Member";
}) {
  if (role === "Member") return null;
  return (
    <span
      className={`rounded-full px-2 py-0.5 text-[10px] font-semibold ${
        role === "Owner"
          ? "bg-asquare-primary text-on-primary"
          : "bg-asquare-muted text-primary"
      }`}
    >
      {role === "Administrator" ? "Admin" : role}
    </span>
  );
}

const STATUS_COPY: Record<
  ChatConnectionStatus,
  { label: string; dot: string; text: string }
> = {
  idle: { label: "Not connected", dot: "bg-subtle", text: "text-muted" },
  connecting: {
    label: "Connecting…",
    dot: "bg-asquare-warning animate-pulse",
    text: "text-asquare-warning",
  },
  connected: { label: "Online", dot: "bg-asquare-success", text: "text-muted" },
  reconnecting: {
    label: "Reconnecting…",
    dot: "bg-asquare-warning animate-pulse",
    text: "text-asquare-warning",
  },
  offline: {
    label: "Offline: messages will send when you are back",
    dot: "bg-asquare-destructive",
    text: "text-asquare-destructive",
  },
  unauthorized: {
    label: "Signed out",
    dot: "bg-asquare-destructive",
    text: "text-asquare-destructive",
  },
};

/** A person's presence: "Online" with a green dot, or "Offline". */
export function PresenceLabel({ online }: { online: boolean }) {
  return (
    <span
      data-testid="chat-presence"
      data-online={online}
      className={`inline-flex items-center gap-1.5 ${online ? "text-asquare-success" : "text-muted"}`}
    >
      <span
        aria-hidden
        className={`h-2 w-2 rounded-full ${online ? "bg-asquare-success" : "bg-subtle"}`}
      />
      {online ? "Online" : "Offline"}
    </span>
  );
}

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
      <div
        className={`flex max-h-[88vh] w-full flex-col rounded-2xl border border-asquare-border bg-asquare-panel text-primary shadow-card ${widthClass}`}
      >
        <div className="flex items-center justify-between border-b border-asquare-border px-5 py-4">
          <h3 className="text-base font-semibold">{title}</h3>
          <IconButton label="Close" onClick={onClose}>
            <span aria-hidden className="text-lg leading-none">
              ×
            </span>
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
