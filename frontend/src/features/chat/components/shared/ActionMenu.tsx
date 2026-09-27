"use client";

import {
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
  type KeyboardEvent,
  type ReactNode,
} from "react";
import { createPortal } from "react-dom";
import { FiMoreHorizontal } from "react-icons/fi";
import type { IconType } from "react-icons";
import { IconButton } from "./chat-ui";

export interface ActionMenuItem {
  key: string;
  label: string;
  icon?: ReactNode;
  danger?: boolean;
  disabled?: boolean;
  onSelect: () => void;
}

const MENU_MARGIN = 8;

/**
 * A small "more" menu. Like the reaction picker it is drawn in a portal with fixed coordinates taken from its button
 * and clamped to the window, because inside a scrolling list it would be clipped by the list's edges.
 */
export function ActionMenu({
  label,
  items,
  className = "",
  testId,
  onOpenChange,
  icon: Icon = FiMoreHorizontal,
}: {
  label: string;
  items: ActionMenuItem[];
  className?: string;
  testId?: string;
  /** Lets a parent keep the trigger visible (for example a hover-only button) while the menu is open. */
  onOpenChange?: (open: boolean) => void;
  /** The trigger icon; horizontal dots by default. */
  icon?: IconType;
}) {
  const [open, setOpen] = useState(false);
  const [pos, setPos] = useState<{ top: number; left: number } | null>(null);
  const wrapRef = useRef<HTMLDivElement>(null);
  const menuRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);

  useEffect(() => onOpenChange?.(open), [open, onOpenChange]);

  const close = (returnFocus = false) => {
    setOpen(false);
    if (returnFocus) buttonRef.current?.focus();
  };

  // Right-aligned under the button (above it when there is no room), inside the window.
  useLayoutEffect(() => {
    if (!open || !wrapRef.current || !menuRef.current) return;
    const button = wrapRef.current.getBoundingClientRect();
    const menu = menuRef.current.getBoundingClientRect();
    const left = Math.min(
      Math.max(MENU_MARGIN, button.right - menu.width),
      window.innerWidth - menu.width - MENU_MARGIN,
    );
    const below = button.bottom + 4;
    const top =
      below + menu.height <= window.innerHeight - MENU_MARGIN
        ? below
        : Math.max(MENU_MARGIN, button.top - menu.height - 4);
    setPos({ top, left });
  }, [open]);

  // Once placed, move focus into the menu so it can be used from the keyboard.
  useEffect(() => {
    if (pos)
      menuRef.current
        ?.querySelector<HTMLButtonElement>("button:not(:disabled)")
        ?.focus();
  }, [pos]);

  useEffect(() => {
    if (!open) return;
    const onDown = (event: MouseEvent) => {
      const target = event.target as Node;
      if (
        !wrapRef.current?.contains(target) &&
        !menuRef.current?.contains(target)
      )
        setOpen(false);
    };
    const dismiss = () => setOpen(false);
    document.addEventListener("mousedown", onDown);
    window.addEventListener("resize", dismiss);
    window.addEventListener("scroll", dismiss, true);
    return () => {
      document.removeEventListener("mousedown", onDown);
      window.removeEventListener("resize", dismiss);
      window.removeEventListener("scroll", dismiss, true);
    };
  }, [open]);

  const onMenuKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key === "Escape") {
      event.preventDefault();
      close(true);
      return;
    }
    if (event.key !== "ArrowDown" && event.key !== "ArrowUp") return;
    event.preventDefault();
    const buttons = Array.from(
      menuRef.current?.querySelectorAll<HTMLButtonElement>(
        "button:not(:disabled)",
      ) ?? [],
    );
    if (buttons.length === 0) return;
    const index = buttons.indexOf(document.activeElement as HTMLButtonElement);
    const next = event.key === "ArrowDown" ? index + 1 : index - 1;
    buttons[(next + buttons.length) % buttons.length].focus();
  };

  return (
    <div ref={wrapRef} className={`relative ${className}`}>
      <IconButton
        ref={buttonRef}
        label={label}
        aria-haspopup="menu"
        aria-expanded={open}
        data-testid={testId}
        onClick={() => {
          setPos(null);
          setOpen(!open);
        }}
      >
        <Icon aria-hidden />
      </IconButton>
      {open &&
        createPortal(
          <div
            ref={menuRef}
            role="menu"
            aria-label={label}
            onKeyDown={onMenuKeyDown}
            style={{
              position: "fixed",
              top: pos?.top ?? 0,
              left: pos?.left ?? 0,
              visibility: pos ? "visible" : "hidden",
            }}
            className="z-[60] min-w-[12rem] rounded-xl border border-asquare-border bg-asquare-panel p-1 text-sm shadow-card"
          >
            {items.map((item) => (
              <button
                key={item.key}
                type="button"
                role="menuitem"
                disabled={item.disabled}
                data-action={item.key}
                onClick={() => {
                  close(true);
                  item.onSelect();
                }}
                className={`flex w-full items-center gap-2 rounded-lg px-3 py-2 text-left transition hover:bg-asquare-muted focus-visible:bg-asquare-muted focus-visible:outline-none disabled:cursor-not-allowed disabled:opacity-40 ${item.danger ? "text-asquare-destructive" : "text-primary"}`}
              >
                {item.icon && (
                  <span aria-hidden className="text-base">
                    {item.icon}
                  </span>
                )}
                {item.label}
              </button>
            ))}
          </div>,
          document.body,
        )}
    </div>
  );
}
