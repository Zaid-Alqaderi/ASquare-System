"use client";

import { useCallback, useEffect, useState } from "react";
import { api, describeApiError } from "@/shared/lib/api";
import type { ProfileActivityItem } from "@/shared/lib/api";
import { PROFILE_ACTIVITY_PAGE_SIZE } from "../config";

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

/** The caller's recent actions from Shared Audit, newest first, appended one page at a time. */
export function useProfileActivity() {
  const [items, setItems] = useState<ProfileActivityItem[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    const target = Math.max(page, 1);
    setLoading(true);
    api.profiles
      .activity(
        { page: target, pageSize: PROFILE_ACTIVITY_PAGE_SIZE },
        controller.signal,
      )
      .then((result) => {
        setItems((current) =>
          target === 1 ? result.items : [...current, ...result.items],
        );
        setTotalCount(result.totalCount);
        setError(null);
      })
      .catch((caught) => {
        if (!isAbort(caught))
          setError(
            describeApiError(caught, "Your activity could not be loaded."),
          );
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [page, reloadKey]);

  const loadMore = useCallback(
    () => setPage((current) => Math.max(current, 1) + 1),
    [],
  );
  const retry = useCallback(() => setReloadKey((key) => key + 1), []);

  return {
    items,
    totalCount,
    loading,
    error,
    hasMore: items.length < totalCount,
    loadMore,
    retry,
  };
}
