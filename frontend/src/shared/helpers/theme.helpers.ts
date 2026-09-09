import { DEFAULT_THEME, THEME_VALUES } from "@/shared/config";
import { LEGACY_LOCAL_STORAGE_KEYS } from "@/shared/lib/persistence/keys";
import {
  getLocalStorage,
  LOCAL_STORAGE_KEYS,
  removeLocalStorage,
  saveLocalStorage,
} from "@/shared/lib/persistence";
import type { Theme } from "@/shared/types";

export function isTheme(value: unknown): value is Theme {
  return (
    typeof value === "string" &&
    (THEME_VALUES as readonly string[]).includes(value)
  );
}

function readLegacyStoredTheme(): Theme | null {
  if (typeof window === "undefined") {
    return null;
  }

  try {
    for (const key of LEGACY_LOCAL_STORAGE_KEYS.theme) {
      const stored = window.localStorage.getItem(key);
      if (isTheme(stored)) {
        return stored;
      }
    }
  } catch {
    return null;
  }

  return null;
}

function persistTheme(theme: Theme): void {
  saveLocalStorage(LOCAL_STORAGE_KEYS.theme, theme);

  for (const key of LEGACY_LOCAL_STORAGE_KEYS.theme) {
    removeLocalStorage(key);
  }
}

export function readStoredTheme(): Theme | null {
  const stored = getLocalStorage<unknown>(LOCAL_STORAGE_KEYS.theme);
  if (isTheme(stored)) {
    return stored;
  }

  const legacy = readLegacyStoredTheme();
  if (!legacy) {
    return null;
  }

  persistTheme(legacy);
  return legacy;
}

export function writeStoredTheme(theme: Theme): void {
  persistTheme(theme);
}

export function getInitialTheme(): Theme {
  return readStoredTheme() ?? DEFAULT_THEME;
}

export function applyThemeClass(theme: Theme): void {
  if (typeof document === "undefined") {
    return;
  }

  const root = document.documentElement;
  root.classList.toggle("light", theme === "light");
  root.classList.toggle("dark", theme === "dark");
  root.dataset.theme = theme;
  root.style.colorScheme = theme;
}
