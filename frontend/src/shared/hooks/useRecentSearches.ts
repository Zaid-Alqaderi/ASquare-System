"use client";

import { useCallback, useEffect, useState } from "react";
import {
  clearRecentSearches,
  readRecentSearches,
  removeRecentSearch,
  writeRecentSearch,
} from "@/shared/helpers/search.helpers";
import type { SearchItem } from "@/shared/types";

export function useRecentSearches() {
  const [recentSearches, setRecentSearches] = useState<SearchItem[]>([]);

  useEffect(() => {
    setRecentSearches(readRecentSearches());
  }, []);

  const rememberSearch = useCallback(
    (item: SearchItem) => {
      setRecentSearches(writeRecentSearch(item));
    },
    [],
  );

  const forgetSearch = useCallback(
    (item: Pick<SearchItem, "id" | "type">) => {
      setRecentSearches(removeRecentSearch(item));
    },
    [],
  );

  const clearSearches = useCallback(() => {
    setRecentSearches(clearRecentSearches());
  }, []);

  return { recentSearches, rememberSearch, forgetSearch, clearSearches };
}
