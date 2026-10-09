"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import type { MouseEvent, ReactNode } from "react";
import { useEmployeeUsername } from "@/shared/hooks/useEmployeeGender";

interface ProfileAvatarLinkProps {
  employeeId: string | null | undefined;
  children: ReactNode;
  className?: string;
  /**
   * The avatar sits inside another clickable element (e.g. a card's own `onClick`, or a row `<button>`) whose
   * action must not also fire. Renders a non-anchor clickable span that stops the event and navigates itself,
   * instead of a real `<a>` — an anchor cannot legally nest inside a `<button>`.
   */
  stopPropagation?: boolean;
}

/**
 * Wraps a display-only avatar so clicking it opens that employee's public profile at `/{username}`. Renders
 * `children` unwrapped (no link) while the username hasn't resolved yet, so an avatar never briefly points at
 * a broken href. Intentionally not built into `Avatar`/`UserAvatar` themselves — picker and selector call sites
 * (PeoplePicker, chat recipient pickers, ...) import those directly and must stay unaffected.
 */
export function ProfileAvatarLink({
  employeeId,
  children,
  className,
  stopPropagation = false,
}: ProfileAvatarLinkProps) {
  const router = useRouter();
  const username = useEmployeeUsername(employeeId);

  if (!username) {
    return <span className={className}>{children}</span>;
  }

  const href = `/${username}`;

  if (stopPropagation) {
    const handleClick = (event: MouseEvent<HTMLSpanElement>) => {
      event.preventDefault();
      event.stopPropagation();
      router.push(href);
    };

    return (
      <span
        role="link"
        tabIndex={0}
        className={className ? `cursor-pointer ${className}` : "cursor-pointer"}
        onClick={handleClick}
        onKeyDown={(event) => {
          if (event.key === "Enter" || event.key === " ") {
            event.preventDefault();
            event.stopPropagation();
            router.push(href);
          }
        }}
      >
        {children}
      </span>
    );
  }

  return (
    <Link href={href} className={className}>
      {children}
    </Link>
  );
}
