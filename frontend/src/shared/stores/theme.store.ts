"use client";

import { create } from "zustand";
import { immer } from "zustand/middleware/immer";
import { DEFAULT_THEME } from "@/shared/config";
import type { Theme, ThemeState } from "@/shared/types";
import {
  applyThemeClass,
  getInitialTheme,
  writeStoredTheme,
} from "@/shared/helpers/theme.helpers";

export const useThemeStore = create<ThemeState>()(
  immer((set, get) => ({
    theme: DEFAULT_THEME,
    // hydration: whether the theme has been loaded from the browser's localStorage
    hydrated: false,

    setTheme: (theme: Theme) => {
      writeStoredTheme(theme);
      applyThemeClass(theme);
      set((state) => {
        state.theme = theme;
      });
    },

    toggleTheme: () => {
      const nextTheme: Theme = get().theme === "dark" ? "light" : "dark";
      get().setTheme(nextTheme);
    },

    hydrate: () => {
      const theme = getInitialTheme();
      applyThemeClass(theme);
      set((state) => {
        state.theme = theme;
        state.hydrated = true;
      });
    },
  })),
);
