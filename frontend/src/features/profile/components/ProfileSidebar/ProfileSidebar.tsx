"use client";

import Link from "next/link";
import { useEffect, useRef } from "react";
import { createPortal } from "react-dom";
import { MdClose, MdLogout } from "react-icons/md";
import { UserAvatar } from "@/shared/components/ui";
import {
  employeeDisplayName,
  useCurrentEmployee,
} from "@/shared/hooks/useCurrentEmployee";
import { useSignOut } from "@/shared/hooks/useSignOut";
import { PROFILE_HREF } from "../../config";
import { PROFILE_CONTENT } from "../../content";
import { useMyAvatar, useProfileSummary } from "../../hooks";
import { ProfileProjects } from "../ProfileProjects";
import { ProfileTasks } from "../ProfileTasks";

interface ProfileSidebarProps {
  open: boolean;
  onClose: () => void;
}

/** Quick access from the top bar: who I am, my next tasks and projects, and a way to the full profile page. */
export default function ProfileSidebar({ open, onClose }: ProfileSidebarProps) {
  const copy = PROFILE_CONTENT.sidebar;
  const employee = useCurrentEmployee();
  const avatar = useMyAvatar();
  const { summary, loading } = useProfileSummary(open);
  const { signOut, pending } = useSignOut();
  const panel = useRef<HTMLDivElement>(null);
  const name = employeeDisplayName(employee) ?? PROFILE_CONTENT.fallbackName;
  const subtitle = [
    summary?.profile?.jobTitle,
    summary?.profile?.department?.displayName,
  ]
    .filter(Boolean)
    .join(" · ");

  useEffect(() => {
    if (!open) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    document.addEventListener("keydown", onKey);
    panel.current?.querySelector<HTMLElement>("[data-autofocus]")?.focus();
    return () => document.removeEventListener("keydown", onKey);
  }, [open, onClose]);

  if (!open) return null;

  // Portaled to <body>: the top bar's backdrop-blur makes it the containing block for `fixed` children, which would
  // otherwise size and clip this drawer to the header instead of the viewport.
  return createPortal(
    <div className="fixed inset-0 z-50">
      <div
        aria-hidden
        className="absolute inset-0 bg-black/40"
        onClick={onClose}
      />
      <div
        ref={panel}
        role="dialog"
        aria-modal="true"
        aria-label={copy.title}
        data-testid="profile-sidebar"
        className="absolute inset-y-0 right-0 flex w-full max-w-sm flex-col overflow-y-auto border-l border-asquare-border bg-asquare-panel text-primary shadow-card"
      >
        <div className="flex items-center justify-between border-b border-asquare-border px-5 py-4">
          <h2 className="font-semibold">{copy.title}</h2>
          <button
            type="button"
            onClick={onClose}
            data-autofocus
            aria-label={copy.close}
            className="grid size-8 place-items-center rounded-lg text-muted transition-colors hover:bg-asquare-muted hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring"
          >
            <MdClose className="size-5" aria-hidden />
          </button>
        </div>

        <Link
          href={PROFILE_HREF}
          onClick={onClose}
          aria-label={copy.openProfile}
          className="flex items-center gap-3 border-b border-asquare-border px-5 py-4 transition-colors hover:bg-asquare-muted/50"
        >
          <UserAvatar
            name={name}
            image={avatar.url}
            employeeId={employee?.employeeId}
            gender={summary?.profile?.gender}
            size="xl"
            showStatus={false}
          />
          <span className="min-w-0">
            <span className="block truncate font-semibold">{name}</span>
            {employee?.email && (
              <span className="block truncate text-xs text-muted">
                {employee.email}
              </span>
            )}
            {subtitle && (
              <span className="block truncate text-xs text-muted">
                {subtitle}
              </span>
            )}
          </span>
        </Link>

        <div className="flex-1 space-y-6 px-5 py-5">
          <ProfileTasks
            tasks={summary?.tasks.items ?? []}
            loading={loading}
            failed={summary?.tasks.failed ?? false}
            onNavigate={onClose}
          />
          <ProfileProjects
            projects={summary?.projects.items ?? []}
            loading={loading}
            failed={summary?.projects.failed ?? false}
            onNavigate={onClose}
          />
        </div>

        <div className="border-t border-asquare-border">
          <button
            type="button"
            disabled={pending}
            onClick={() => void signOut()}
            data-testid="sign-out"
            className="flex w-full items-center gap-3 px-5 py-3 text-left text-sm font-medium transition-colors hover:bg-asquare-muted focus-visible:bg-asquare-muted focus-visible:outline-none disabled:cursor-wait disabled:opacity-60"
          >
            <MdLogout className="size-4 text-asquare-destructive" aria-hidden />
            {pending ? copy.signingOut : copy.signOut}
          </button>
        </div>
      </div>
    </div>,
    document.body,
  );
}
