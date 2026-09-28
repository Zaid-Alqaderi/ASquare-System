"use client";

import { create } from "zustand";
import { immer } from "zustand/middleware/immer";
import type { NotificationState } from "@/shared/types";

export const useNotificationStore = create<NotificationState>()(
  immer((set) => ({
    // No notification source exists yet, so the list starts empty.
    notifications: [],

    markAsRead: (id) =>
      set((state) => {
        const item = state.notifications.find((n) => n.id === id);
        if (item) item.read = true;
      }),

    markAllAsRead: () =>
      set((state) => {
        state.notifications.forEach((n) => {
          n.read = true;
        });
      }),

    remove: (id) =>
      set((state) => {
        state.notifications = state.notifications.filter((n) => n.id !== id);
      }),

    clearAll: () =>
      set((state) => {
        state.notifications = [];
      }),
  })),
);

export const selectUnreadCount = (state: {
  notifications: { read: boolean }[];
}) => state.notifications.filter((n) => !n.read).length;
