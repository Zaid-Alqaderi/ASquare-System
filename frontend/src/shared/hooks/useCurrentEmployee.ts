"use client";

import { useEffect, useState } from "react";
import { api } from "@/shared/lib/api";
import type { CurrentEmployee } from "@/shared/lib/api";

/** The signed-in employee from GET /api/v1/me (null until it answers or if it fails). Shared so the shell asks once. */
let inFlight: Promise<CurrentEmployee | null> | null = null;

export function useCurrentEmployee() {
  const [employee, setEmployee] = useState<CurrentEmployee | null>(null);
  useEffect(() => {
    let active = true;
    inFlight ??= api.session.me().catch(() => null);
    void inFlight.then((value) => {
      if (active) setEmployee(value);
      // Let a failed lookup be retried by the next mount.
      if (value === null) inFlight = null;
    });
    return () => {
      active = false;
    };
  }, []);
  return employee;
}

export const employeeDisplayName = (employee: CurrentEmployee | null) =>
  employee
    ? `${employee.firstName} ${employee.lastName}`.trim() || employee.email
    : null;

/** Forget the cached answer, e.g. on sign-out so the next sign-in doesn't see the previous account's identity. */
export function invalidateCurrentEmployee() {
  inFlight = null;
}
