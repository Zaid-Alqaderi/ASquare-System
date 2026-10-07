"use client";

import { useEffect, useState } from "react";
import { api, type ProfileGender } from "@/shared/lib/api";

const cache = new Map<string, ProfileGender | null>();
const inflight = new Map<string, Promise<ProfileGender | null>>();

function load(employeeId: string): Promise<ProfileGender | null> {
  const cached = cache.get(employeeId);
  if (cached !== undefined) return Promise.resolve(cached);

  const existing = inflight.get(employeeId);
  if (existing) return existing;

  const promise = api.profiles
    .byId(employeeId)
    .then((profile) => profile?.gender ?? null)
    .catch(() => null)
    .then((gender) => {
      cache.set(employeeId, gender);
      inflight.delete(employeeId);
      return gender;
    });
  inflight.set(employeeId, promise);
  return promise;
}

/**
 * An employee's recorded gender, fetched once per id and cached in memory; null while unknown, loading, or never
 * recorded. Lets avatar components pick the right default illustration even when the caller's own data (a task
 * assignee, a calendar attendee, ...) does not carry gender itself.
 */
export function useEmployeeGender(employeeId: string | null | undefined): ProfileGender | null {
  const [gender, setGender] = useState<ProfileGender | null>(
    employeeId ? cache.get(employeeId) ?? null : null,
  );

  useEffect(() => {
    if (!employeeId) {
      setGender(null);
      return;
    }
    let active = true;
    void load(employeeId).then((value) => {
      if (active) setGender(value);
    });
    return () => {
      active = false;
    };
  }, [employeeId]);

  return gender;
}
