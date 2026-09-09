import { THEME_VALUES } from "@/shared/config/theme.config";

export type Theme = (typeof THEME_VALUES)[number];

export type ThemeState = {
  theme: Theme;
  hydrated: boolean;
  setTheme: (theme: Theme) => void;
  toggleTheme: () => void;
  hydrate: () => void;
};
