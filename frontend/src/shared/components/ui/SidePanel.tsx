"use client";

import { useEffect, useId, useRef, useState, type ReactNode } from "react";

/**
 * Slide-over panel (Sheet/Drawer) opening from the right, without a route change. No shared primitive existed for
 * this before it was added (D-040); `features/work/components/Projects/ProjectDrawer`, which had its own inline
 * version of this markup, was later retired (D-041) rather than migrated to it — this stays the one place it's used.
 */
export function SidePanel({
  title,
  onClose,
  children,
  maxWidthClassName = "max-w-xl",
}: {
  title: ReactNode;
  onClose: () => void;
  children: ReactNode;
  maxWidthClassName?: string;
}) {
  const [shown, setShown] = useState(false);
  const closeRef = useRef<HTMLButtonElement>(null);
  const titleId = useId();

  useEffect(() => {
    const opener =
      document.activeElement instanceof HTMLElement
        ? document.activeElement
        : null;
    const frame = requestAnimationFrame(() => setShown(true));
    closeRef.current?.focus();
    const scroll = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    return () => {
      cancelAnimationFrame(frame);
      document.body.style.overflow = scroll;
      opener?.focus();
    };
  }, []);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onClose]);

  return (
    <div
      className="fixed inset-0 z-40"
      role="dialog"
      aria-modal="true"
      aria-labelledby={titleId}
    >
      <button
        type="button"
        aria-label="Close"
        tabIndex={-1}
        onClick={onClose}
        className={`absolute inset-0 h-full w-full cursor-default bg-black/50 backdrop-blur-sm transition-opacity duration-200 motion-reduce:transition-none ${
          shown ? "opacity-100" : "opacity-0"
        }`}
      />

      <aside
        className={`absolute inset-y-0 right-0 flex w-full flex-col border-l border-asquare-border bg-asquare-panel shadow-2xl transition-transform duration-300 ease-out motion-reduce:transition-none ${maxWidthClassName} ${
          shown ? "translate-x-0" : "translate-x-full"
        }`}
      >
        <header className="flex items-center justify-between gap-4 border-b border-asquare-border px-6 py-4">
          <h2 id={titleId} className="truncate font-semibold text-primary">
            {title}
          </h2>
          <button
            ref={closeRef}
            type="button"
            onClick={onClose}
            aria-label="Close"
            className="-m-2 flex h-10 w-10 shrink-0 cursor-pointer items-center justify-center rounded-lg text-muted transition-colors duration-200 hover:bg-asquare-primary/10 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary"
          >
            <span aria-hidden className="text-lg">
              &times;
            </span>
          </button>
        </header>
        <div className="flex-1 space-y-4 overflow-y-auto px-6 py-6 text-xs">
          {children}
        </div>
      </aside>
    </div>
  );
}
