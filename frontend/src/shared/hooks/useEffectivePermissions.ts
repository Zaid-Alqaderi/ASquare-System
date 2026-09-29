"use client";

import { useEffect, useState } from "react";
import { organizationApi, type MyPermissions } from "@/shared/lib/api";

/**
 * The caller's effective committee permission codes and role codes (D-042), shared so the shell asks once.
 * UI gating only: the backend enforces every rule itself. `null` until it answers or if it fails.
 */
let inFlight: Promise<MyPermissions | null> | null = null;

export function useEffectivePermissions() {
  const [value, setValue] = useState<MyPermissions | null>(null);
  useEffect(() => {
    let active = true;
    inFlight ??= organizationApi.myPermissions().catch(() => null);
    void inFlight.then((result) => {
      if (active) setValue(result);
      if (result === null) inFlight = null;
    });
    return () => {
      active = false;
    };
  }, []);
  return value;
}

/** Forget the cached answer, e.g. after the CEO changes committee grants. */
export function invalidateEffectivePermissions() {
  inFlight = null;
}

export function hasPermission(value: MyPermissions | null, code: string) {
  return value?.permissions.includes(code) ?? false;
}

export function hasRole(value: MyPermissions | null, roleCode: string) {
  return value?.roleCodes.includes(roleCode) ?? false;
}
