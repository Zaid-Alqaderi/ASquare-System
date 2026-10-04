"use client";

import { useEffect, useState, type ReactNode } from "react";
import {
  INTERNAL_API_URL,
  MAIN_FRONTEND_URL,
  SESSION_ME_PATH,
} from "@/features/mfa/config";

const SESSION_CHECK_TIMEOUT_MS = 4000;

// A visitor who already holds a valid session has no business on any MFA page (challenge, enrollment, home): they are
// sent straight to the app and the page never renders. Fails open (page shown) when the Host cannot be reached, since
// the Host still rejects anything that needs a session it cannot verify. The middleware does the same check before the
// page is even served; this covers deployments where the session cookie is not visible to this origin's server.
async function hasHostSession(): Promise<boolean> {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), SESSION_CHECK_TIMEOUT_MS);

  try {
    const response = await fetch(
      `${INTERNAL_API_URL.replace(/\/$/, "")}${SESSION_ME_PATH}`,
      {
        method: "GET",
        credentials: "include",
        headers: { Accept: "application/json" },
        cache: "no-store",
        signal: controller.signal,
      },
    );
    return response.status === 200;
  } catch {
    return false;
  } finally {
    clearTimeout(timer);
  }
}

export function SessionGate({ children }: { children: ReactNode }) {
  const [state, setState] = useState<"loading" | "anonymous" | "redirecting">(
    "loading",
  );

  useEffect(() => {
    let cancelled = false;

    void hasHostSession().then((exists) => {
      if (cancelled) {
        return;
      }

      if (exists) {
        setState("redirecting");
        window.location.replace(MAIN_FRONTEND_URL);
        return;
      }

      setState("anonymous");
    });

    return () => {
      cancelled = true;
    };
  }, []);

  return state === "anonymous" ? <>{children}</> : null;
}
