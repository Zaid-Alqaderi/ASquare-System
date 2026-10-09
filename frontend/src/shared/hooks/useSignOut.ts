"use client";

import { useCallback, useRef, useState } from "react";
import { HUMAN_IDENTITY_LOGIN_URL } from "@/shared/config/auth.config";
import { api } from "@/shared/lib/api";
import { invalidateCurrentEmployee } from "@/shared/hooks/useCurrentEmployee";
import { invalidateEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import { invalidateVendorCapabilities } from "@/shared/hooks/useVendorCapabilities";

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
      await api.session.logout();
    } catch {
      // Always leave the app shell, even if logout already cleared the session.
    } finally {
      // Defense-in-depth: the navigation below resets JS module state on a normal browser, but these
      // module-level "ask once" caches must never survive a sign-out regardless of how we leave this page -
      // a stale cache here means the next account to sign in sees the previous account's permissions/capabilities.
      invalidateCurrentEmployee();
      invalidateEffectivePermissions();
      invalidateVendorCapabilities();
      window.location.replace(HUMAN_IDENTITY_LOGIN_URL);
    }
  }, []);

  return { signOut, pending };
}
