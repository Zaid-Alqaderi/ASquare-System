"use client";

import { create } from "zustand";

/** One conversation with unread messages, as the notification bell lists it. */
export interface ChatUnreadItem {
  conversationId: string;
  title: string;
  preview: string;
  unread: number;
  /** ISO time of the newest message, for ordering. */
  at: string;
}

interface ChatUnreadState {
  /** Unread messages across all non-archived conversations. */
  total: number;
  items: ChatUnreadItem[];
  set: (items: ChatUnreadItem[]) => void;
}

/**
 * Filled by the chat feature (which owns the live connection) and read by the shell (sidebar dot, notification bell),
 * so `shared` never has to import from `features`.
 */
export const useChatUnreadStore = create<ChatUnreadState>((set) => ({
  total: 0,
  items: [],
  set: (items) =>
    set({ items, total: items.reduce((sum, item) => sum + item.unread, 0) }),
}));
