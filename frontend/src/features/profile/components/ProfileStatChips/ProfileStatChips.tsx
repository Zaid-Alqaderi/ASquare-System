"use client";

import Link from "next/link";
import { useChatUnreadStore } from "@/shared/stores/chat-unread.store";
import {
  PROFILE_CHAT_HREF,
  PROFILE_PROJECTS_HREF,
  PROFILE_TASKS_HREF,
} from "../../config";
import { PROFILE_CONTENT } from "../../content";
import type { ProfileSummary } from "../../hooks";

interface ProfileStatChipsProps {
  summary: ProfileSummary | null;
  loading: boolean;
}

const count = (
  section: { total: number; truncated: boolean; failed: boolean } | undefined,
  loading: boolean,
) =>
  loading && !section
    ? "…"
    : !section || section.failed
      ? "–"
      : `${section.total}${section.truncated ? "+" : ""}`;

/** Counts come from the same summary the previews use, so a chip always matches the list under it. */
export default function ProfileStatChips({
  summary,
  loading,
}: ProfileStatChipsProps) {
  const unreadChats = useChatUnreadStore(
    (state) => state.items.filter((item) => !item.read).length,
  );
  const labels = PROFILE_CONTENT.stats;
  const chips = [
    {
      label: labels.tasks,
      value: count(summary?.tasks, loading),
      href: PROFILE_TASKS_HREF,
    },
    {
      label: labels.projects,
      value: count(summary?.projects, loading),
      href: PROFILE_PROJECTS_HREF,
    },
    {
      label: labels.chats,
      value: String(unreadChats),
      href: PROFILE_CHAT_HREF,
    },
  ];

  return (
    <ul className="flex flex-wrap gap-2">
      {chips.map((chip) => (
        <li key={chip.label}>
          <Link
            href={chip.href}
            className="inline-flex items-baseline gap-2 rounded-full border border-asquare-border bg-asquare-muted/50 px-3 py-1.5 text-xs text-muted transition-colors hover:border-asquare-border-strong hover:text-primary"
          >
            <b className="text-sm font-semibold tabular-nums text-primary">
              {chip.value}
            </b>
            {chip.label}
          </Link>
        </li>
      ))}
    </ul>
  );
}
