"use client";

import { Suspense } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useId, type KeyboardEvent } from "react";
import type { SecretCategory } from "@/shared/lib/api";
import { SECRET_MANAGEMENT_CONTENT } from "../content";
import { CredentialsTabPanel } from "./CredentialsTabPanel";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import { canAdministerCredentials } from "@/shared/lib/authorization";

const DEFAULT_CATEGORY: SecretCategory = "ApiKey";
const CATEGORIES: SecretCategory[] = ["ApiKey", "InternalWorker", "Website"];

function SecretManagementTabs() {
  const copy = SECRET_MANAGEMENT_CONTENT;
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const base = useId();

  const requested = searchParams.get("tab");
  const active =
    CATEGORIES.find((category) => category === requested) ?? DEFAULT_CATEGORY;

  const select = (category: SecretCategory) => {
    const params = new URLSearchParams(searchParams.toString());
    if (category === DEFAULT_CATEGORY) {
      params.delete("tab");
    } else {
      params.set("tab", category);
    }
    const query = params.toString();
    router.replace(query ? `${pathname}?${query}` : pathname, {
      scroll: false,
    });
  };

  const onKeyDown = (event: KeyboardEvent, index: number) => {
    const last = CATEGORIES.length - 1;
    const next =
      event.key === "ArrowRight"
        ? index === last
          ? 0
          : index + 1
        : event.key === "ArrowLeft"
          ? index === 0
            ? last
            : index - 1
          : event.key === "Home"
            ? 0
            : event.key === "End"
              ? last
              : null;
    if (next === null) return;
    event.preventDefault();
    select(CATEGORIES[next]);
  };

  return (
    <div>
      <div
        role="tablist"
        aria-label="Secret categories"
        className="flex gap-1 overflow-x-auto border-b border-asquare-border"
      >
        {CATEGORIES.map((category, index) => {
          const selected = category === active;
          return (
            <button
              key={category}
              type="button"
              role="tab"
              id={`${base}-tab-${category}`}
              aria-selected={selected}
              aria-controls={`${base}-panel-${category}`}
              tabIndex={selected ? 0 : -1}
              onClick={() => select(category)}
              onKeyDown={(event) => onKeyDown(event, index)}
              className={`-mb-px shrink-0 border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors duration-200 ${
                selected
                  ? "border-asquare-primary text-asquare-primary"
                  : "border-transparent text-muted hover:text-primary"
              }`}
            >
              {copy.tabs[category].label}
            </button>
          );
        })}
      </div>
      <div
        key={active}
        role="tabpanel"
        id={`${base}-panel-${active}`}
        aria-labelledby={`${base}-tab-${active}`}
        className="pt-6"
      >
        <CredentialsTabPanel category={active} />
      </div>
    </div>
  );
}

/**
 * Secret / API Key Management: three tabs (API Keys default, Internal/Workers, Websites) over the same underlying
 * credential lifecycle — create, rotate, revoke, one-time reveal, audit history. Tab state lives in the URL
 * (`?tab=`), so `useSearchParams` requires this to render inside a `<Suspense>` boundary.
 */
export function SecretManagementPage() {
  const copy = SECRET_MANAGEMENT_CONTENT;
  const permissions = useEffectivePermissions();
  if (!canAdministerCredentials(permissions)) return null;

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-lg font-semibold text-primary">{copy.title}</h1>
        <p className="mt-1 max-w-2xl text-sm text-muted">{copy.sub}</p>
      </div>
      <Suspense fallback={<p className="text-sm text-muted">…</p>}>
        <SecretManagementTabs />
      </Suspense>
    </div>
  );
}
