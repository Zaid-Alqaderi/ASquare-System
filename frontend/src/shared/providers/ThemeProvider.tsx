"use client";

import { useEffect, type ReactNode } from "react";
import { useThemeStore } from "@/shared/stores/theme.store";

export function ThemeProvider({ children }: { children: ReactNode }) {
  const hydrate = useThemeStore((state) => state.hydrate);

  useEffect(() => {
    hydrate();
  }, [hydrate]);

  return <>{children}</>;
}
