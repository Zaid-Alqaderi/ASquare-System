"use client";

import { useEffect, useState } from "react";
import { api, type ProfileGender } from "@/shared/lib/api";

interface EmployeeDirectorySlice {
  gender: ProfileGender | null;
  username: string | null;
}

const cache = new Map<string, EmployeeDirectorySlice>();
const inflight = new Map<string, Promise<EmployeeDirectorySlice>>();

const EMPTY_SLICE: EmployeeDirectorySlice = { gender: null, username: null };

function load(employeeId: string): Promise<EmployeeDirectorySlice> {
  const cached = cache.get(employeeId);
  if (cached !== undefined) return Promise.resolve(cached);

  const existing = inflight.get(employeeId);
  if (existing) return existing;

  const promise = api.profiles
    .byId(employeeId)
    .then((profile): EmployeeDirectorySlice =>
      profile
        ? { gender: profile.gender, username: profile.username }
        : EMPTY_SLICE,
    )
    .catch(() => EMPTY_SLICE)
    .then((slice) => {
      cache.set(employeeId, slice);
      inflight.delete(employeeId);
      return slice;
    });
  inflight.set(employeeId, promise);
  return promise;
}

function useEmployeeDirectorySlice(
  employeeId: string | null | undefined,
): EmployeeDirectorySlice {
  const [slice, setSlice] = useState<EmployeeDirectorySlice>(
    employeeId ? cache.get(employeeId) ?? EMPTY_SLICE : EMPTY_SLICE,
  );

  useEffect(() => {
    if (!employeeId) {
      setSlice(EMPTY_SLICE);
      return;
    }
    let active = true;
    void load(employeeId).then((value) => {
      if (active) setSlice(value);
    });
    return () => {
      active = false;
    };
  }, [employeeId]);

  return slice;
}

/**
 * An employee's recorded gender, fetched once per id and cached in memory; null while unknown, loading, or never
 * recorded. Lets avatar components pick the right default illustration even when the caller's own data (a task
 * assignee, a calendar attendee, ...) does not carry gender itself.
 */
export function useEmployeeGender(
  employeeId: string | null | undefined,
): ProfileGender | null {
  return useEmployeeDirectorySlice(employeeId).gender;
}

/**
 * An employee's public profile username, fetched once per id and cached in memory (shares the cache with
 * `useEmployeeGender`, so looking up both for the same avatar costs one network call, not two); null while
 * unknown or loading. Used to make display-only avatars link to `/{username}`.
 */
export function useEmployeeUsername(
  employeeId: string | null | undefined,
): string | null {
  return useEmployeeDirectorySlice(employeeId).username;
}
