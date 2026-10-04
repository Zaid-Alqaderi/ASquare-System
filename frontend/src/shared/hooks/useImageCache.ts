"use client";

import { useEffect, useState, useSyncExternalStore } from "react";

const TTL_MS = 5 * 60 * 1000;

interface Entry {
  promise: Promise<string | null>;
  at: number;
}

const cache = new Map<string, Entry>();
const versions = new Map<string, number>();
const listeners = new Set<() => void>();

const versionOf = (key: string) => versions.get(key) ?? 0;

/**
 * Drops a cached image and tells every mounted `useCachedImage(key, ...)` for that key to fetch again right away,
 * instead of waiting out the TTL. Called right after the image behind a key changes, e.g. a fresh avatar upload.
 */
export function forgetCachedImage(key: string) {
  cache.delete(key);
  versions.set(key, versionOf(key) + 1);
  listeners.forEach((listener) => listener());
}

function lookup(key: string, load: () => Promise<Blob | null>): Promise<string | null> {
  const hit = cache.get(key);
  if (hit && Date.now() - hit.at < TTL_MS) return hit.promise;

  // Share one in-flight promise across callers, but only keep it after a settled success/404-null.
  // Auth races and network blips must NOT poison the cache with a 5-minute "no image" result —
  // that is what made chat avatars stick on initials.
  let settle!: (value: string | null) => void;
  const shared = new Promise<string | null>((resolve) => {
    settle = resolve;
  });
  cache.set(key, { promise: shared, at: Date.now() });

  void load()
    .then((blob) => {
      const url = blob ? URL.createObjectURL(blob) : null;
      cache.set(key, { promise: Promise.resolve(url), at: Date.now() });
      settle(url);
    })
    .catch(() => {
      cache.delete(key);
      settle(null);
    });

  return shared;
}

/**
 * A blob-backed image (object URL), fetched once per `key` and shared by every caller using that key while it stays
 * fresh. `load` must be a stable function for a given `key` (wrap it in `useCallback`/`useMemo` at the call site, or
 * pass one that only closes over `key` itself) — this hook does not guard against a `load` that changes without `key`
 * changing, the same way any other effect dependency works.
 */
export function useCachedImage(key: string | null, load: () => Promise<Blob | null>): string | null {
  // Subscribed so a `forgetCachedImage` call re-fetches at once, instead of every mounted image waiting out its TTL.
  const version = useSyncExternalStore(
    (onStoreChange) => {
      listeners.add(onStoreChange);
      return () => listeners.delete(onStoreChange);
    },
    () => (key ? versionOf(key) : 0),
    () => 0,
  );
  const [state, setState] = useState<{ key: string | null; version: number; url: string | null }>({
    key: null,
    version: -1,
    url: null,
  });

  useEffect(() => {
    if (!key) return;
    let active = true;
    void lookup(key, load).then((url) => {
      if (!active) return;
      setState({ key, version, url });
    });
    return () => {
      active = false;
    };
  }, [key, version, load]);

  return key && state.key === key && state.version === version ? state.url : null;
}
