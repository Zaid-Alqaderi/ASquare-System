/**
 * Generic "fetch every page" helper for internal API list endpoints. Every list endpoint validates `pageSize`
 * against its own server-enforced max (100 today, across every module) - callers must page through results rather
 * than requesting one oversized page, or the request 400s with "pageSize must be between 1 and 100."
 *
 * `maxPages` is a caller-chosen safety cap: once it is not enough to reach `totalCount`, the result is reported as
 * `truncated` instead of looping forever or silently dropping rows.
 */

export interface CollectedList<T> {
  items: T[];
  /** True when the backend holds more rows than `maxPages` pages could collect. */
  truncated: boolean;
}

export async function collectPages<T>(
  fetchPage: (page: number) => Promise<{ items: T[]; totalCount: number }>,
  maxPages: number,
): Promise<CollectedList<T>> {
  const items: T[] = [];
  for (let page = 1; page <= maxPages; page += 1) {
    const result = await fetchPage(page);
    items.push(...result.items);
    if (items.length >= result.totalCount) return { items, truncated: false };
    if (result.items.length === 0) break;
  }
  return { items, truncated: true };
}
