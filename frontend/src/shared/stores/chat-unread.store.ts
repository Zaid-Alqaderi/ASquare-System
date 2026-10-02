"use client";

import { create } from "zustand";

const MAX_ITEMS = 40;

/** One conversation shown in the notification bell (unread or recently read). */
export interface ChatUnreadItem {
  conversationId: string;
  title: string;
  preview: string;
  unread: number;
  /** ISO time of the newest message, for ordering. */
  at: string;
  /** False while there are unread messages; stays in the list after being opened. */
  read: boolean;
}

interface ChatUnreadState {
  /** Unread messages across all non-archived conversations (sidebar badge). */
  total: number;
  items: ChatUnreadItem[];
  /** Merge live unread conversations; previously listed ones that are no longer unread stay as read. */
  set: (liveUnread: Omit<ChatUnreadItem, "read">[]) => void;
  /** Optimistic mark when the user opens a chat notification. */
  markConversationRead: (conversationId: string) => void;
  /** Drop every item (e.g. chat feature unmount). */
  clear: () => void;
  /** Remove only already-read bell rows; live unread stay. */
  clearRead: () => void;
}

function unreadTotal(items: Pick<ChatUnreadItem, "unread" | "read">[]) {
  return items
    .filter((item) => !item.read)
    .reduce((sum, item) => sum + item.unread, 0);
}

/**
 * Filled by the chat feature (which owns the live connection) and read by the shell (sidebar dot, notification bell),
 * so `shared` never has to import from `features`.
 */
export const useChatUnreadStore = create<ChatUnreadState>((set) => ({
  total: 0,
  items: [],

  set: (liveUnread) =>
    set((state) => {
      const byId = new Map(
        state.items.map((item) => [item.conversationId, item] as const),
      );
      const liveIds = new Set(liveUnread.map((item) => item.conversationId));

      for (const item of liveUnread) {
        byId.set(item.conversationId, { ...item, read: false });
      }

      for (const [id, existing] of byId) {
        if (!liveIds.has(id) && !existing.read) {
          byId.set(id, { ...existing, unread: 0, read: true });
        }
      }

      const items = [...byId.values()]
        .sort((a, b) => b.at.localeCompare(a.at))
        .slice(0, MAX_ITEMS);

      return {
        items,
        total: liveUnread.reduce((sum, item) => sum + item.unread, 0),
      };
    }),

  markConversationRead: (conversationId) =>
    set((state) => {
      const items = state.items.map((item) =>
        item.conversationId === conversationId
          ? { ...item, unread: 0, read: true }
          : item,
      );
      return { items, total: unreadTotal(items) };
    }),

  clear: () => set({ items: [], total: 0 }),

  clearRead: () =>
    set((state) => ({
      items: state.items.filter((item) => !item.read),
      total: state.total,
    })),
}));
