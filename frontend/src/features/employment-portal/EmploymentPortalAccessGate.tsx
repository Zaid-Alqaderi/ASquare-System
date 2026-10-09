"use client";

import { useEffect, useState, type ReactNode } from "react";
import { ForbiddenPage } from "@/shared/components/ui";
import { organizationApi } from "@/shared/lib/api";
import { canViewEmployment } from "@/shared/lib/authorization";

/**
 * Keeps the Employment Portal nav link visible only to eligible roles, then asks Organization
 * (`GET /api/v1/organization/me/permissions`) before rendering any page under /employment-portal.
 * Backend still enforces the same CEO/`Employees.View` rule on every data API.
 */
export function EmploymentPortalAccessGate({ children }: { children: ReactNode }) {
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
          authorized: canViewEmployment(permissions),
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
  }, []);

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
        message={
          user.error ??
          "Only the CEO or employees with Employees.View may open the Employment Portal."
        }
      />
    );
  }

  return children;
}
