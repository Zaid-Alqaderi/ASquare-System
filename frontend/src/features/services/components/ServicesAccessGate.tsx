"use client";

import { useEffect, useState, type ReactNode } from "react";
import { ForbiddenPage } from "@/shared/components/ui";
import { organizationApi, type MyPermissions } from "@/shared/lib/api";
import {
  canAccessApiEcosystem,
  canAccessWebsites,
} from "@/shared/lib/authorization";

export type ServicesAccessKind = "websites" | "api-ecosystem";

function isAuthorized(kind: ServicesAccessKind, permissions: MyPermissions) {
  return kind === "websites"
    ? canAccessWebsites(permissions)
    : canAccessApiEcosystem(permissions);
}

function deniedMessage(kind: ServicesAccessKind) {
  return kind === "websites"
    ? "Only the CEO or global Administration can open Websites."
    : "Only the CEO can open API Ecosystem.";
}

/**
 * Keeps SERVICES nav links visible, then asks Organization (`GET /api/v1/organization/me/permissions`)
 * before rendering the page. Backend still enforces the same roles on the data APIs.
 */
export function ServicesAccessGate({
  kind,
  children,
}: {
  kind: ServicesAccessKind;
  children: ReactNode;
}) {
  const [user, setUser] = useState<{
    loading: boolean;
    authorized: boolean | null;
    error: string | null;
  }>({ loading: true, authorized: null, error: null });

  useEffect(() => {
    const controller = new AbortController();
    setUser({ loading: true, authorized: null, error: null });

    void organizationApi
      .myPermissions(controller.signal)
      .then((permissions) => {
        if (controller.signal.aborted) return;
        setUser({
          loading: false,
          authorized: isAuthorized(kind, permissions),
          error: null,
        });
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        const name =
          error && typeof error === "object" && "name" in error
            ? String((error as { name?: string }).name)
            : "";
        if (name === "AbortError") return;
        setUser({
          loading: false,
          authorized: false,
          error: "Could not verify your role with the server. Try again.",
        });
      });

    return () => controller.abort();
  }, [kind]);

  if (user.loading) {
    return (
      <p
        role="status"
        className="rounded-xl border border-asquare-border bg-asquare-panel p-6 text-sm text-muted"
      >
        Checking access…
      </p>
    );
  }

  if (!user.authorized) {
    return (
      <ForbiddenPage
        title="Forbidden"
        message={user.error ?? deniedMessage(kind)}
      />
    );
  }

  return children;
}
