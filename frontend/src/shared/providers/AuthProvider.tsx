"use client";

import {
  createContext,
  useContext,
  useEffect,
  useState,
  type ReactNode,
} from "react";
import { HUMAN_IDENTITY_LOGIN_URL } from "@/shared/config/auth.config";
import {
  getCurrentEmployee,
  InternalApiError,
  type CurrentEmployee,
} from "@/shared/lib/api";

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
      try {
        const current = await getCurrentEmployee();
        if (!cancelled) {
          setEmployee(current);
          setReady(true);
        }
      } catch (error) {
        if (cancelled) {
          return;
        }
        if (error instanceof InternalApiError && error.status === 401) {
          window.location.assign(HUMAN_IDENTITY_LOGIN_URL);
          return;
        }
        window.location.assign(HUMAN_IDENTITY_LOGIN_URL);
      }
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

  return <AuthContext.Provider value={employee}>{children}</AuthContext.Provider>;
}
