"use client";

import type { ProfileSummary } from "../../hooks";
import { ProfileAvatarEditor } from "../ProfileAvatarEditor";
import { ProfileStatChips } from "../ProfileStatChips";

interface ProfileHeaderProps {
  name: string;
  summary: ProfileSummary | null;
  loading: boolean;
}

export default function ProfileHeader({
  name,
  summary,
  loading,
}: ProfileHeaderProps) {
  const role = [
    summary?.profile?.jobTitle,
    summary?.profile?.department?.displayName,
  ]
    .filter(Boolean)
    .join(" · ");

  return (
    <header className="flex flex-col items-center gap-6 rounded-xl border border-asquare-border bg-asquare-panel p-6 shadow-card sm:flex-row sm:items-start">
      <ProfileAvatarEditor name={name} gender={summary?.profile?.gender} />
      <div className="min-w-0 space-y-3 text-center sm:pt-2 sm:text-left">
        <div>
          <h1 className="truncate text-2xl font-semibold">{name}</h1>
          {role && <p className="mt-1 text-sm text-muted">{role}</p>}
        </div>
        <ProfileStatChips summary={summary} loading={loading} />
      </div>
    </header>
  );
}
