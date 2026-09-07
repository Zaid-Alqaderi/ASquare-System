"use client";

import { useCallback, useEffect, useState } from "react";
import {
  readRecentSearches,
  writeRecentSearch,
} from "@/shared/helpers/search.helpers";
import type { SearchItem } from "@/shared/types";

export function useRecentSearches() {
  const [recentSearches, setRecentSearches] = useState<SearchItem[]>([]);

  useEffect(() => {
    setRecentSearches(readRecentSearches());
  }, []);

  const rememberSearch = useCallback((item: SearchItem) => {
    setRecentSearches(writeRecentSearch(item));
  }, []);

  return { recentSearches, rememberSearch };
}
