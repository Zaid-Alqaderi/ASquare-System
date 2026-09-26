import { SEARCH_META, SEARCH_RECENT_LIMIT } from "@/shared/config";
import {
  getLocalStorage,
  LOCAL_STORAGE_KEYS,
  removeLocalStorage,
  saveLocalStorage,
} from "@/shared/lib/persistence";
import type { SearchItem, SearchKind } from "@/shared/types";

function isSearchKind(value: unknown): value is SearchKind {
  return typeof value === "string" && value in SEARCH_META;
}

function isSearchItem(value: unknown): value is SearchItem {
  if (!value || typeof value !== "object") return false;

  const item = value as Record<string, unknown>;
  return (
    typeof item.id === "string" &&
    typeof item.name === "string" &&
    typeof item.href === "string" &&
    isSearchKind(item.type)
  );
}

function resolveSearchItem(
  item: SearchItem,
  catalog: SearchItem[],
): SearchItem {
  return catalog.find((entry) => entry.id === item.id) ?? item;
}

export function readRecentSearches(catalog: SearchItem[]): SearchItem[] {
  const stored = getLocalStorage<unknown>(LOCAL_STORAGE_KEYS.recentSearches);
  if (!Array.isArray(stored)) return [];

  const items: SearchItem[] = [];

  for (const entry of stored) {
    if (!isSearchItem(entry)) continue;

    const live = resolveSearchItem(entry, catalog);
    if (items.some((item) => item.id === live.id)) continue;

    items.push(live);
    if (items.length >= SEARCH_RECENT_LIMIT) break;
  }

  return items;
}

export function writeRecentSearch(
  item: SearchItem,
  catalog: SearchItem[],
): SearchItem[] {
  const next = [
    item,
    ...readRecentSearches(catalog).filter((entry) => entry.id !== item.id),
  ].slice(0, SEARCH_RECENT_LIMIT);

  saveLocalStorage(LOCAL_STORAGE_KEYS.recentSearches, next);
  return next;
}

export function removeRecentSearch(
  id: string,
  catalog: SearchItem[],
): SearchItem[] {
  const next = readRecentSearches(catalog).filter((entry) => entry.id !== id);

  if (next.length === 0) {
    removeLocalStorage(LOCAL_STORAGE_KEYS.recentSearches);
  } else {
    saveLocalStorage(LOCAL_STORAGE_KEYS.recentSearches, next);
  }
  return next;
}

export function clearRecentSearches(): SearchItem[] {
  removeLocalStorage(LOCAL_STORAGE_KEYS.recentSearches);
  return [];
}
