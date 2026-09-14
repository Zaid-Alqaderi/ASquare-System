"use client";

import { useCallback, useRef, useState } from "react";
import { HUMAN_IDENTITY_LOGIN_URL } from "@/shared/config/auth.config";
import { endBrowserSession } from "@/shared/lib/api";

export function useSignOut() {
  const pendingRef = useRef(false);
  const [pending, setPending] = useState(false);

  const signOut = useCallback(async () => {
    if (pendingRef.current) {
      return;
    }

    pendingRef.current = true;
    setPending(true);

    try {
      await endBrowserSession();
    } catch {
      // Always leave the app shell, even if logout already cleared the session.
    } finally {
      window.location.replace(HUMAN_IDENTITY_LOGIN_URL);
    }
  }, []);

  return { signOut, pending };
}
