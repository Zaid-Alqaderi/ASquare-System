export const LOCAL_STORAGE_KEYS = {
  theme: "asquare:theme",
  recentSearches: "asquare:recent-searches",
} as const;

export const LEGACY_LOCAL_STORAGE_KEYS = {
  theme: ["asquare-theme", "a-square-theme"],
} as const;
