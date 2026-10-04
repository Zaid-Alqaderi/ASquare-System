"use client";

import {
  createContext,
  useContext,
  useEffect,
  useState,
  type ReactNode,
} from "react";
import { HUMAN_IDENTITY_LOGIN_URL } from "@/shared/config/auth.config";
import { api, type CurrentEmployee } from "@/shared/lib/api";
import { checkSession, leaveApp } from "./sessionCheck";

const AuthContext = createContext<CurrentEmployee | null>(null);

export function useCurrentEmployee() {
  const employee = useContext(AuthContext);
  if (!employee) {
    throw new Error("useCurrentEmployee must be used inside AuthGate.");
  }
  return employee;
}

export function AuthGate({ children }: { children: ReactNode }) {
  const [employee, setEmployee] = useState<CurrentEmployee | null>(null);
  const [ready, setReady] = useState(false);

  useEffect(() => {
    let cancelled = false;

    void (async () => {
      const session = await checkSession(() => api.session.me());
      if (cancelled) {
        return;
      }

      if (session.kind === "active") {
        setEmployee(session.employee);
        setReady(true);
        return;
      }

      // Not Active: never render children. "inactive" (verified, but PendingOnboarding or Deactivated) has its session
      // ended first so the login page shows its form instead of bouncing them back here; "unknown" (could not verify)
      // only ends the session when one may exist. See leaveApp.
      await leaveApp(session, {
        logout: (signal) => api.session.logout(signal),
        redirectToLogin: () =>
          window.location.replace(HUMAN_IDENTITY_LOGIN_URL),
      });
    })();

    return () => {
      cancelled = true;
    };
  }, []);

  if (!ready || !employee) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-asquare-bg text-sm text-muted">
        Checking your session…
      </div>
    );
  }

  return (
    <AuthContext.Provider value={employee}>{children}</AuthContext.Provider>
  );
}
