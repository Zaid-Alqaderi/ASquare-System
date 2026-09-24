"use client";

import type { ReactNode } from "react";
import { AuthGate } from "@/shared/providers/AuthProvider";

/**
 * Root client providers. AuthGate must wrap the entire app so no page can
 * render workspace UI before Host session cookies are verified.
 */
export function AppProviders({ children }: { children: ReactNode }) {
  return <AuthGate>{children}</AuthGate>;
}
