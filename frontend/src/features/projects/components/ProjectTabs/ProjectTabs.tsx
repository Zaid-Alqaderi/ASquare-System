"use client";

import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useId, type KeyboardEvent, type ReactNode } from "react";
import { DEFAULT_PROJECT_TAB, PROJECT_TABS } from "../../config";

/**
 * Tab bar whose state lives in the URL (`?tab=`), not local state, so a tab is deep-linkable and survives a
 * refresh. Visual language and keyboard nav match `features/profile/components/ProfileTabs`; only the state
 * source differs (URL vs `useState`). Reads `useSearchParams`, so callers must render this inside a `<Suspense>`.
 */
export function ProjectTabs({
  panels,
}: {
  panels: Record<string, ReactNode>;
}) {
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const base = useId();

  const requested = searchParams.get("tab");
  const showSetupGuide = searchParams.get("setup") === "1";
  const activeTab =
    PROJECT_TABS.find((tab) => tab.id === requested) ?? PROJECT_TABS[0];

  const select = (id: string) => {
    const params = new URLSearchParams(searchParams.toString());
    if (id === DEFAULT_PROJECT_TAB) {
      params.delete("tab");
    } else {
      params.set("tab", id);
    }
    const query = params.toString();
    router.replace(query ? `${pathname}?${query}` : pathname, {
      scroll: false,
    });
  };

  const onKeyDown = (event: KeyboardEvent, index: number) => {
    const last = PROJECT_TABS.length - 1;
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
    select(PROJECT_TABS[next].id);
  };

  return (
    <div>
      {showSetupGuide && (
        <div className="mb-4 rounded-xl border border-asquare-primary/30 bg-asquare-primary/10 p-4 text-sm text-primary">
          <p className="font-semibold">Project setup: 1. Add members 2. Create and assign board tasks 3. Add files and dates</p>
          <p className="mt-1 text-xs text-muted">
            Start here with the project team. The Board will then limit assignment choices to those members.
          </p>
        </div>
      )}
      <div
        role="tablist"
        aria-label="Project sections"
        className="flex gap-1 overflow-x-auto border-b border-asquare-border"
      >
        {PROJECT_TABS.map((tab, index) => {
          const selected = tab.id === activeTab.id;
          return (
            <button
              key={tab.id}
              type="button"
              role="tab"
              id={`${base}-tab-${tab.id}`}
              aria-selected={selected}
              aria-controls={`${base}-panel-${tab.id}`}
              tabIndex={selected ? 0 : -1}
              onClick={() => select(tab.id)}
              onKeyDown={(event) => onKeyDown(event, index)}
              className={`-mb-px shrink-0 border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors duration-200 ${
                selected
                  ? "border-asquare-primary text-asquare-primary"
                  : "border-transparent text-muted hover:text-primary"
              }`}
            >
              {tab.label}
            </button>
          );
        })}
      </div>
      <div
        key={activeTab.id}
        role="tabpanel"
        id={`${base}-panel-${activeTab.id}`}
        aria-labelledby={`${base}-tab-${activeTab.id}`}
        className="animate-tab-panel pt-6"
      >
        {panels[activeTab.id]}
      </div>
    </div>
  );
}
