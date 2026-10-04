"use client";

import { useCallback, useEffect, useState, useSyncExternalStore } from "react";
import { api } from "@/shared/lib/api";

const STORAGE_KEY = "asquare.chat.desktop-notifications";
const listeners = new Set<() => void>();

function read(): boolean {
  try {
    return window.localStorage.getItem(STORAGE_KEY) === "1";
  } catch {
    return false;
  }
}

/** Turns the preference on or off. Turning it on does not request permission by itself — call `requestPermission` first. */
export function setDesktopNotificationsEnabled(enabled: boolean) {
  try {
    window.localStorage.setItem(STORAGE_KEY, enabled ? "1" : "0");
  } catch {
    /* private mode or blocked storage: the choice just lasts until reload */
  }
  listeners.forEach((listener) => listener());
}

/** Whether the browser supports the Notification API at all (absent in some in-app/embedded webviews). */
export const desktopNotificationsSupported = () =>
  typeof window !== "undefined" && "Notification" in window;

export async function requestNotificationPermission(): Promise<NotificationPermission> {
  if (!desktopNotificationsSupported()) return "denied";
  if (Notification.permission !== "default") return Notification.permission;
  return Notification.requestPermission();
}

/** The on/off preference (a plain per-device toggle, not a full do-not-disturb schedule: none existed to build on). */
export function useDesktopNotificationsEnabled(): boolean {
  return useSyncExternalStore(
    (onStoreChange) => {
      listeners.add(onStoreChange);
      const onStorage = (event: StorageEvent) => {
        if (event.key === STORAGE_KEY) onStoreChange();
      };
      window.addEventListener("storage", onStorage);
      return () => {
        listeners.delete(onStoreChange);
        window.removeEventListener("storage", onStorage);
      };
    },
    read,
    () => false,
  );
}

/** The server-backed employee preference, mirrored locally so message delivery can check it synchronously. */
export function useDesktopNotificationPreference() {
  const enabled = useDesktopNotificationsEnabled();
  const [rowVersion, setRowVersion] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    const controller = new AbortController();
    api.chat.notificationPreference
      .get(controller.signal)
      .then((preference) => {
        setDesktopNotificationsEnabled(preference.desktopNotificationsEnabled);
        setRowVersion(preference.rowVersion);
        setError(null);
      })
      .catch((caught) => {
        if (!(caught instanceof DOMException && caught.name === "AbortError")) setError(caught);
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, []);

  const update = useCallback(async (next: boolean) => {
    try {
      const preference = await api.chat.notificationPreference.update(next, rowVersion);
      setDesktopNotificationsEnabled(preference.desktopNotificationsEnabled);
      setRowVersion(preference.rowVersion);
      setError(null);
    } catch (caught) {
      setError(caught);
      throw caught;
    }
  }, [rowVersion]);

  return { enabled, loading, error, update };
}

/** Live browser permission state, so the toggle can explain a "denied" state instead of silently doing nothing. */
export function useNotificationPermission(): NotificationPermission | "unsupported" {
  return useSyncExternalStore(
    (onStoreChange) => {
      listeners.add(onStoreChange);
      return () => listeners.delete(onStoreChange);
    },
    () => (desktopNotificationsSupported() ? Notification.permission : "unsupported"),
    () => "unsupported",
  );
}

/** Re-reads permission after a request (browsers do not fire a change event for it) and notifies the toggle. */
export function refreshNotificationPermission() {
  listeners.forEach((listener) => listener());
}

/**
 * Shows one desktop notification for a new message, if the preference is on, permission is granted, and the tab is
 * not already looking at that conversation. Clicking it focuses this tab and opens the conversation.
 */
export function notifyNewMessage(options: {
  conversationId: string;
  title: string;
  body: string;
  isCurrentlyOpenAndVisible: boolean;
}) {
  if (options.isCurrentlyOpenAndVisible) return;
  if (!desktopNotificationsSupported() || Notification.permission !== "granted") return;
  if (!read()) return;

  try {
    const notification = new Notification(options.title, {
      body: options.body,
      tag: `asquare-chat-${options.conversationId}`,
    });
    notification.onclick = () => {
      window.focus();
      window.location.href = `/communication/chat?c=${encodeURIComponent(options.conversationId)}`;
      notification.close();
    };
  } catch {
    /* a notification is a courtesy, never worth surfacing an error for */
  }
}
