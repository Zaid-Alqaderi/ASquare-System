"use client";

import type { ReactNode } from "react";
import { NavigationProvider, ThemeProvider } from "@/shared/providers";

export default function Providers({ children }: { children: ReactNode }) {
  return (
    <ThemeProvider>
      <NavigationProvider>{children}</NavigationProvider>
    </ThemeProvider>
  );
}
