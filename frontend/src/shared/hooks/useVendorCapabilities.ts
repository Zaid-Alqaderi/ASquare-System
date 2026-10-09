"use client";

import { useEffect, useState } from "react";
import { api, type VendorCapabilities } from "@/shared/lib/api";

/**
 * The caller's Vendor Directory capabilities (D-012 / D-042), shared so the shell asks once.
 * UI gating only: the backend enforces every rule itself. `null` until it answers or if it fails.
 */
let inFlight: Promise<VendorCapabilities | null> | null = null;

export function useVendorCapabilities() {
  const [value, setValue] = useState<VendorCapabilities | null>(null);
  useEffect(() => {
    let active = true;
    inFlight ??= api.vendors.capabilities().catch(() => null);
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

/** Forget the cached answer, e.g. on sign-out so the next sign-in doesn't see the previous account's capabilities. */
export function invalidateVendorCapabilities() {
  inFlight = null;
}
