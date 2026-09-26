"use client";

import { useCallback, useEffect, useState } from "react";
import {
  clearRecentSearches,
  readRecentSearches,
  removeRecentSearch,
  writeRecentSearch,
} from "@/shared/helpers/search.helpers";
import type { SearchItem } from "@/shared/types";

export function useRecentSearches(catalog: SearchItem[]) {
  const [recentSearches, setRecentSearches] = useState<SearchItem[]>([]);

  useEffect(() => {
    setRecentSearches(readRecentSearches(catalog));
  }, [catalog]);

  const rememberSearch = useCallback(
    (item: SearchItem) => {
      setRecentSearches(writeRecentSearch(item, catalog));
    },
    [catalog],
  );

  const forgetSearch = useCallback(
    (id: string) => {
      setRecentSearches(removeRecentSearch(id, catalog));
    },
    [catalog],
  );

  const clearSearches = useCallback(() => {
    setRecentSearches(clearRecentSearches());
  }, []);

  return { recentSearches, rememberSearch, forgetSearch, clearSearches };
}
