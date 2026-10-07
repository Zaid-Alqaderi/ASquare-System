"use client";

import { useCallback, useRef, useState } from "react";
import { MdKeyboardArrowDown } from "react-icons/md";
import { UserAvatar } from "@/shared/components/ui";
import {
  employeeDisplayName,
  useCurrentEmployee,
} from "@/shared/hooks/useCurrentEmployee";
import { PROFILE_CONTENT } from "../../content";
import { useMyAvatar } from "../../hooks";
import { ProfileSidebar } from "../ProfileSidebar";

/**
 * The top-bar name and avatar. Clicking it opens the profile sidebar. The name and email come from the real session
 * (GET /api/v1/me); until that answers a neutral "Account" label is shown rather than someone else's name.
 */
export default function ProfileMenu() {
  const [open, setOpen] = useState(false);
  const trigger = useRef<HTMLButtonElement>(null);
  const employee = useCurrentEmployee();
  const avatar = useMyAvatar();
  const label = employeeDisplayName(employee) ?? PROFILE_CONTENT.fallbackName;
  const email = employee?.email ?? null;

  const close = useCallback(() => {
    setOpen(false);
    trigger.current?.focus();
  }, []);

  return (
    <div className="relative flex items-center">
      <button
        ref={trigger}
        type="button"
        onClick={() => setOpen(true)}
        aria-haspopup="dialog"
        aria-expanded={open}
        aria-label={`${PROFILE_CONTENT.trigger} ${label}`}
        data-testid="account-menu-trigger"
        className="flex cursor-pointer items-center gap-2 rounded-xl border border-transparent py-1 pl-1 pr-1 transition-colors duration-200 hover:border-asquare-border hover:bg-asquare-muted focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring sm:pr-2"
      >
        <UserAvatar name={label} image={avatar.url} employeeId={employee?.employeeId} />
        <span className="hidden min-w-0 text-left lg:block">
          <span className="block max-w-40 truncate text-xs font-semibold text-primary">
            {label}
          </span>
          {email && (
            <span className="block max-w-40 truncate text-[10px] text-muted">
              {email}
            </span>
          )}
        </span>
        <MdKeyboardArrowDown
          className="hidden size-4 text-subtle lg:block"
          aria-hidden
        />
      </button>
      <ProfileSidebar open={open} onClose={close} />
    </div>
  );
}
