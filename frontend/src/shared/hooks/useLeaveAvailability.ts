"use client";

import { useEffect, useState } from "react";
import { api } from "@/shared/lib/api";

/** Today as yyyy-MM-dd in the viewer's local time zone (not UTC, which can be a day off). */
export function todayDateString(): string {
  const now = new Date();
  const offsetMs = now.getTimezoneOffset() * 60_000;
  return new Date(now.getTime() - offsetMs).toISOString().slice(0, 10);
}

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

/**
 * Employee ids among `employeeIds` who are on approved leave covering `date` (yyyy-MM-dd), read from the Leave
 * module's single source of truth for availability (spec: approved vacation makes an employee unavailable for new
 * assignments on the covered dates, date-aware rather than "has any future leave"). Pass `null` for `date` to skip
 * the check (e.g. a form whose relevant date is not chosen yet).
 */
export function useLeaveUnavailableIds(
  employeeIds: string[],
  date: string | null,
): string[] {
  const [unavailableIds, setUnavailableIds] = useState<string[]>([]);
  const employeeIdsKey = employeeIds.join(",");

  useEffect(() => {
    if (!date || employeeIdsKey === "") {
      setUnavailableIds([]);
      return;
    }

    const controller = new AbortController();
    api.leave
      .availability(employeeIdsKey.split(","), date, controller.signal)
      .then((result) =>
        setUnavailableIds(
          result.entries
            .filter((entry) => entry.isOnLeave)
            .map((entry) => entry.employeeId),
        ),
      )
      .catch((error) => {
        if (!isAbort(error)) setUnavailableIds([]);
      });
    return () => controller.abort();
  }, [date, employeeIdsKey]);

  return unavailableIds;
}
