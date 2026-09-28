"use client";

import Link from "next/link";
import { useEffect, useId, useRef, useState } from "react";
import {
  MdClose,
  MdDoneAll,
  MdNotificationsNone,
  MdOutlineDeleteSweep,
} from "react-icons/md";
import { IconButton } from "@/shared/components/ui/Buttons";
import { useChatUnreadStore } from "@/shared/stores/chat-unread.store";
import {
  selectUnreadCount,
  useNotificationStore,
} from "@/shared/stores/notification.store";

const actionButtonClass =
  "inline-flex cursor-pointer items-center gap-1.5 rounded-lg px-2 py-1 text-xs font-medium text-muted transition-colors duration-200 hover:bg-asquare-muted hover:text-asquare-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring disabled:cursor-not-allowed disabled:opacity-50 disabled:hover:bg-transparent disabled:hover:text-muted";

export function NotificationButton() {
  const panelId = useId();
  const containerRef = useRef<HTMLDivElement>(null);
  const [open, setOpen] = useState(false);

  const notifications = useNotificationStore((s) => s.notifications);
  const notificationUnread = useNotificationStore(selectUnreadCount);
  // Unread chat messages are listed first, one row per conversation; they clear by being read in the chat.
  const messageItems = useChatUnreadStore((s) => s.items);
  const messageUnread = useChatUnreadStore((s) => s.total);
  const unreadCount = notificationUnread + messageUnread;
  const markAsRead = useNotificationStore((s) => s.markAsRead);
  const markAllAsRead = useNotificationStore((s) => s.markAllAsRead);
  const remove = useNotificationStore((s) => s.remove);
  const clearAll = useNotificationStore((s) => s.clearAll);

  const hasNotifications = notifications.length > 0;
  const hasAnything = hasNotifications || messageItems.length > 0;
  const label =
    unreadCount > 0
      ? `Notifications, ${unreadCount} unread`
      : "Notifications, no new notifications";

  useEffect(() => {
    if (!open) return;
    const onPointerDown = (event: MouseEvent) => {
      if (!containerRef.current?.contains(event.target as Node)) {
        setOpen(false);
      }
    };
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") setOpen(false);
    };
    document.addEventListener("mousedown", onPointerDown);
    document.addEventListener("keydown", onKeyDown);
    return () => {
      document.removeEventListener("mousedown", onPointerDown);
      document.removeEventListener("keydown", onKeyDown);
    };
  }, [open]);

  return (
    <div ref={containerRef} className="relative">
      <IconButton
        aria-label={label}
        title={label}
        aria-haspopup="dialog"
        aria-expanded={open}
        aria-controls={open ? panelId : undefined}
        onClick={() => setOpen((value) => !value)}
        className="relative overflow-hidden disabled:cursor-wait"
      >
        <MdNotificationsNone className="size-5" aria-hidden />
        {unreadCount > 0 && (
          <span className="absolute right-1.5 top-1.5 size-2 rounded-full bg-asquare-destructive ring-2 ring-asquare-surface-elevated" />
        )}
      </IconButton>

      {open ? (
        <div
          id={panelId}
          role="dialog"
          aria-label="Notifications"
          className="absolute right-0 top-[calc(100%+0.5rem)] z-30 w-80 max-w-[calc(100vw-2rem)] overflow-hidden rounded-xl border border-asquare-border bg-asquare-panel shadow-card"
        >
          <div className="flex items-center justify-between gap-2 border-b border-asquare-border px-3 py-2.5">
            <h2 className="text-sm font-semibold text-primary">
              Notifications
              {unreadCount > 0 ? (
                <span className="ml-2 rounded-full bg-asquare-destructive/10 px-2 py-0.5 text-[10px] font-semibold text-asquare-destructive">
                  {unreadCount} new
                </span>
              ) : null}
            </h2>
          </div>

          {hasAnything ? (
            <ul className="max-h-80 divide-y divide-asquare-border overflow-y-auto">
              {messageItems.slice(0, 8).map((item) => (
                <li
                  key={`chat-${item.conversationId}`}
                  className="flex items-start gap-1 pr-2"
                >
                  <Link
                    href={`/communication/chat?c=${item.conversationId}`}
                    onClick={() => setOpen(false)}
                    data-testid="notification-message"
                    className="flex min-w-0 flex-1 items-start gap-3 px-3 py-2.5 transition-colors duration-200 hover:bg-asquare-muted"
                  >
                    <span
                      aria-hidden
                      className="mt-1.5 size-2 shrink-0 rounded-full bg-asquare-destructive"
                    />
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-sm font-medium text-primary">
                        {item.title}
                      </span>
                      <span className="block truncate text-xs text-subtle">
                        {item.preview}
                      </span>
                    </span>
                    <span className="mt-0.5 shrink-0 rounded-full bg-asquare-destructive px-1.5 py-0.5 text-[10px] font-bold text-on-primary">
                      {item.unread > 99 ? "99+" : item.unread}
                    </span>
                  </Link>
                </li>
              ))}
              {notifications.map((item) => {
                const content = (
                  <>
                    <span
                      aria-hidden
                      className={`mt-1.5 size-2 shrink-0 rounded-full ${
                        item.read ? "bg-transparent" : "bg-asquare-accent"
                      }`}
                    />
                    <span className="min-w-0 flex-1">
                      <span
                        className={`block truncate text-sm ${
                          item.read ? "text-muted" : "font-medium text-primary"
                        }`}
                      >
                        {item.title}
                      </span>
                      {item.description ? (
                        <span className="block truncate text-xs text-subtle">
                          {item.description}
                        </span>
                      ) : null}
                    </span>
                  </>
                );
                return (
                  <li key={item.id} className="flex items-start gap-1 pr-2">
                    {item.href ? (
                      <Link
                        href={item.href}
                        onClick={() => {
                          markAsRead(item.id);
                          setOpen(false);
                        }}
                        className="flex min-w-0 flex-1 items-start gap-3 px-3 py-2.5 transition-colors duration-200 hover:bg-asquare-muted"
                      >
                        {content}
                      </Link>
                    ) : (
                      <button
                        type="button"
                        onClick={() => markAsRead(item.id)}
                        className="flex min-w-0 flex-1 cursor-pointer items-start gap-3 px-3 py-2.5 text-left transition-colors duration-200 hover:bg-asquare-muted"
                      >
                        {content}
                      </button>
                    )}
                    <button
                      type="button"
                      onClick={() => remove(item.id)}
                      aria-label={`Dismiss notification: ${item.title}`}
                      className="mt-2 cursor-pointer rounded-md p-0.5 text-subtle transition-colors duration-200 hover:bg-asquare-input hover:text-asquare-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring"
                    >
                      <MdClose className="size-4" aria-hidden />
                    </button>
                  </li>
                );
              })}
            </ul>
          ) : (
            <div
              role="status"
              aria-live="polite"
              className="flex flex-col items-center gap-2 px-4 py-8 text-center"
            >
              <span className="grid size-10 place-items-center rounded-full bg-asquare-muted text-asquare-primary-300">
                <MdNotificationsNone className="size-5" aria-hidden />
              </span>
              <p className="text-sm font-medium text-primary">
                No new notifications
              </p>
              <p className="text-xs text-muted">
                You&apos;re all caught up. New updates will show up here.
              </p>
            </div>
          )}

          <div className="flex items-center justify-between gap-2 border-t border-asquare-border px-2 py-1.5">
            <button
              type="button"
              onClick={markAllAsRead}
              disabled={unreadCount === 0}
              className={actionButtonClass}
            >
              <MdDoneAll className="size-4" aria-hidden />
              Mark all as read
            </button>
            <button
              type="button"
              onClick={clearAll}
              disabled={!hasNotifications}
              className={actionButtonClass}
            >
              <MdOutlineDeleteSweep className="size-4" aria-hidden />
              Clear all
            </button>
          </div>
        </div>
      ) : null}
    </div>
  );
}
