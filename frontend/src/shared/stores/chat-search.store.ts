"use client";

import { create } from "zustand";

/** One conversation, as the global Ctrl/Cmd+K search offers it ("jump to chat"). */
export interface ChatSearchItem {
  conversationId: string;
  title: string;
}

interface ChatSearchState {
  items: ChatSearchItem[];
  set: (items: ChatSearchItem[]) => void;
}

/**
 * Filled by the chat feature (which owns the live conversation list) and read by the shell's global search bar, so
 * `shared` never has to import from `features`. Mirrors chat-unread.store.ts's pattern, but lists every conversation
 * (read or not) rather than only unread ones.
 */
export const useChatSearchStore = create<ChatSearchState>((set) => ({
  items: [],
  set: (items) => set({ items }),
}));
