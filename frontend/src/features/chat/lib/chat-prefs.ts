"use client";

import { useSyncExternalStore } from "react";

/**
 * Display preferences for what a conversation shows on this device. They only decide what I SEE (delivery/read lines,
 * typing indicators); they are stored in this browser and never change what others see about me.
 */
export interface ChatDisplayPrefs {
  showReadStatus: boolean;
  showTyping: boolean;
}

const DEFAULTS: ChatDisplayPrefs = { showReadStatus: true, showTyping: true };
const KEY = "asquare.chat.display-prefs";

let cache: Record<string, ChatDisplayPrefs> | null = null;
const listeners = new Set<() => void>();

function read(): Record<string, ChatDisplayPrefs> {
  if (cache) return cache;
  try {
    const raw = window.localStorage.getItem(KEY);
    cache = raw ? (JSON.parse(raw) as Record<string, ChatDisplayPrefs>) : {};
  } catch {
    cache = {};
  }
  return cache;
}

function write(next: Record<string, ChatDisplayPrefs>) {
  cache = next;
  try {
    window.localStorage.setItem(KEY, JSON.stringify(next));
  } catch {
    /* private mode or blocked storage: the choice just lasts until reload */
  }
  listeners.forEach((notify) => notify());
}

export function setChatDisplayPref(
  conversationId: string,
  patch: Partial<ChatDisplayPrefs>,
) {
  const current = read();
  write({
    ...current,
    [conversationId]: { ...DEFAULTS, ...current[conversationId], ...patch },
  });
}

const subscribe = (listener: () => void) => {
  listeners.add(listener);
  return () => void listeners.delete(listener);
};

export function useChatDisplayPrefs(conversationId: string): ChatDisplayPrefs {
  const stored = useSyncExternalStore(
    subscribe,
    () => read()[conversationId],
    () => undefined,
  );
  return stored ? { ...DEFAULTS, ...stored } : DEFAULTS;
}
