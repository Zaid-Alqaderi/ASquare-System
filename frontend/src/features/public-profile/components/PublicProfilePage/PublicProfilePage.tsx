"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { Avatar, Panel } from "@/shared/components/ui";
import { PROFILE_HREF } from "@/features/profile/config";
import { useCurrentEmployee } from "@/shared/hooks/useCurrentEmployee";
import {
  api,
  describeApiError,
  type PublicProfile,
} from "@/shared/lib/api";

interface PublicProfilePageProps {
  username: string;
}

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

/**
 * A colleague's read-only profile at `/{username}` — any signed-in employee can open any other employee's
 * page here. Deliberately shows only directory-safe fields (no email/phone, no tasks/projects, no activity):
 * see PublicProfileDto on the backend for exactly what's excluded and why.
 */
export default function PublicProfilePage({ username }: PublicProfilePageProps) {
  const currentEmployee = useCurrentEmployee();
  const [profile, setProfile] = useState<PublicProfile | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    setLoading(true);
    setError(null);
    api.profiles
      .byUsername(username, signal)
      .then((result) => {
        if (signal.aborted) return;
        setProfile(result);
        setLoading(false);
      })
      .catch((caught) => {
        // React mounts, cleans up, and remounts every component once in dev (Strict Mode); the cleanup
        // below aborts this effect's own in-flight request, which must not be shown as a real failure.
        if (isAbort(caught) || signal.aborted) return;
        setError(describeApiError(caught));
        setLoading(false);
      });
    return () => controller.abort();
  }, [username]);

  if (loading) {
    return (
      <div
        aria-hidden
        className="h-40 animate-pulse rounded-xl border border-asquare-border bg-asquare-panel"
      />
    );
  }

  if (error) {
    return (
      <Panel title="Something went wrong">
        <p className="px-5 py-6 text-sm text-muted">{error}</p>
      </Panel>
    );
  }

  if (!profile) {
    return (
      <Panel title="Employee not found">
        <p className="px-5 py-6 text-sm text-muted">
          There is no profile at this address.
        </p>
      </Panel>
    );
  }

  const isSelf = currentEmployee?.employeeId === profile.employeeId;
  const role = [profile.jobTitle, profile.department?.displayName]
    .filter(Boolean)
    .join(" · ");

  return (
    <div className="space-y-6">
      <header className="flex flex-col items-center gap-6 rounded-xl border border-asquare-border bg-asquare-panel p-6 shadow-card sm:flex-row sm:items-start">
        <Avatar
          name={profile.displayName}
          employeeId={profile.employeeId}
          gender={profile.gender}
          size="md"
        />
        <div className="min-w-0 space-y-2 text-center sm:pt-2 sm:text-left">
          <div>
            <h1 className="truncate text-2xl font-semibold">
              {profile.displayName}
            </h1>
            {role && <p className="mt-1 text-sm text-muted">{role}</p>}
          </div>
          {isSelf && (
            <Link
              href={PROFILE_HREF}
              className="text-xs font-semibold text-asquare-primary hover:underline"
            >
              This is you — go to your profile settings
            </Link>
          )}
        </div>
      </header>

      <Panel title="About">
        <div className="space-y-4 px-5 py-5 text-sm">
          {profile.professionalBiography ? (
            <p className="whitespace-pre-wrap text-primary">
              {profile.professionalBiography}
            </p>
          ) : (
            <p className="text-muted">No bio yet.</p>
          )}
          <dl className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            {profile.jobTitle && (
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-subtle">
                  Title
                </dt>
                <dd className="mt-0.5 text-primary">{profile.jobTitle}</dd>
              </div>
            )}
            {profile.department && (
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-subtle">
                  Department
                </dt>
                <dd className="mt-0.5 text-primary">
                  {profile.department.displayName}
                </dd>
              </div>
            )}
            {profile.hireYear && (
              <div>
                <dt className="text-xs font-semibold uppercase tracking-wide text-subtle">
                  At A-Square since
                </dt>
                <dd className="mt-0.5 text-primary">{profile.hireYear}</dd>
              </div>
            )}
          </dl>
        </div>
      </Panel>
    </div>
  );
}
