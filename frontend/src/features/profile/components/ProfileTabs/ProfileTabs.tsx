"use client";

import {
  useId,
  useRef,
  useState,
  type KeyboardEvent,
  type ReactNode,
} from "react";
import { PROFILE_CONTENT } from "../../content";

export interface ProfileTab {
  id: string;
  label: string;
  panel: ReactNode;
}

/**
 * Tab strip with arrow / Home / End navigation. Only the active panel is mounted, so a tab loads its data the first
 * time it is opened; the panel fades and rises in (the `animate-tab-panel` class).
 */
export default function ProfileTabs({ tabs }: { tabs: ProfileTab[] }) {
  const [activeId, setActiveId] = useState(tabs[0].id);
  const base = useId();
  const buttons = useRef<Record<string, HTMLButtonElement | null>>({});
  const active = tabs.find((tab) => tab.id === activeId) ?? tabs[0];

  const select = (id: string) => {
    setActiveId(id);
    buttons.current[id]?.focus();
  };

  const onKeyDown = (event: KeyboardEvent, index: number) => {
    const last = tabs.length - 1;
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
    select(tabs[next].id);
  };

  return (
    <div>
      <div
        role="tablist"
        aria-label={PROFILE_CONTENT.tabs.label}
        className="flex gap-1 border-b border-asquare-border"
      >
        {tabs.map((tab, index) => {
          const selected = tab.id === active.id;
          return (
            <button
              key={tab.id}
              ref={(node) => {
                buttons.current[tab.id] = node;
              }}
              type="button"
              role="tab"
              id={`${base}-tab-${tab.id}`}
              aria-selected={selected}
              aria-controls={`${base}-panel-${tab.id}`}
              tabIndex={selected ? 0 : -1}
              onClick={() => setActiveId(tab.id)}
              onKeyDown={(event) => onKeyDown(event, index)}
              className={`-mb-px border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors duration-200 ${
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
        key={active.id}
        role="tabpanel"
        id={`${base}-panel-${active.id}`}
        aria-labelledby={`${base}-tab-${active.id}`}
        className="animate-tab-panel pt-6"
      >
        {active.panel}
      </div>
    </div>
  );
}
