import { SEARCH_META, SEARCH_RECENT_LIMIT } from "@/shared/config";
import {
  getLocalStorage,
  LOCAL_STORAGE_KEYS,
  removeLocalStorage,
  saveLocalStorage,
} from "@/shared/lib/persistence";
import { searchItemKey } from "./workspace-search.helpers";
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

export function readRecentSearches(): SearchItem[] {
  const stored = getLocalStorage<unknown>(LOCAL_STORAGE_KEYS.recentSearches);
  if (!Array.isArray(stored)) return [];

  const items: SearchItem[] = [];

  for (const entry of stored) {
    if (!isSearchItem(entry)) continue;

    if (items.some((item) => searchItemKey(item) === searchItemKey(entry)))
      continue;

    items.push(entry);
    if (items.length >= SEARCH_RECENT_LIMIT) break;
  }

  return items;
}

export function writeRecentSearch(item: SearchItem): SearchItem[] {
  const next = [
    item,
    ...readRecentSearches().filter(
      (entry) => searchItemKey(entry) !== searchItemKey(item),
    ),
  ].slice(0, SEARCH_RECENT_LIMIT);

  saveLocalStorage(LOCAL_STORAGE_KEYS.recentSearches, next);
  return next;
}

export function removeRecentSearch(
  item: Pick<SearchItem, "id" | "type">,
): SearchItem[] {
  const next = readRecentSearches().filter(
    (entry) => searchItemKey(entry) !== searchItemKey(item),
  );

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
