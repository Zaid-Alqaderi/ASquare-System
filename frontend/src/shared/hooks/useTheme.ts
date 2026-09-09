"use client";

import {
  getInitialTheme,
  readStoredTheme,
  applyThemeClass,
  isTheme,
  writeStoredTheme,
} from "@/shared/helpers/theme.helpers";

export function useTheme() {
  return {
    getInitialTheme,
    readStoredTheme,
    applyThemeClass,
    isTheme,
    writeStoredTheme,
  };
}
