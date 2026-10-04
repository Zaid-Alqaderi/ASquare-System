import type { SearchItem } from "@/shared/types";

export const searchItemKey = (item: Pick<SearchItem, "id" | "type">) =>
  `${item.type}:${item.id}`;

const score = (item: SearchItem, query: string) => {
  const name = item.name.toLowerCase();
  if (name.startsWith(query)) return 0;
  if (name.split(/\s+/).some((word) => word.startsWith(query))) return 1;
  return 2;
};

/** Deduplicate and rank workspace results without changing the backend's authorization boundary. */
export function rankSearchItems(
  items: SearchItem[],
  query: string,
  limit = 6,
): SearchItem[] {
  const normalized = query.trim().toLowerCase();
  if (normalized.length < 2) return [];

  const unique = new Map<string, SearchItem>();
  for (const item of items) {
    if (!item.name.toLowerCase().includes(normalized)) continue;
    unique.set(searchItemKey(item), item);
  }

  return [...unique.values()]
    .sort(
      (left, right) =>
        score(left, normalized) - score(right, normalized) ||
        left.name.localeCompare(right.name),
    )
    .slice(0, limit);
}
