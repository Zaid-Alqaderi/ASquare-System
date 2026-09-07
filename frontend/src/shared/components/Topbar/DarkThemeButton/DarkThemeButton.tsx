"use client";

import { MdWbSunny, MdDarkMode } from "react-icons/md";
import IconButton from "@/shared/components/ui/Buttons/IconButton";
import { useThemeStore } from "@/shared/stores/theme.store";

export default function DarkThemeButton() {
  const theme = useThemeStore((state) => state.theme);
  const hydrated = useThemeStore((state) => state.hydrated);
  const toggleTheme = useThemeStore((state) => state.toggleTheme);

  const isDark = theme === "dark";

  return (
    <IconButton
      onClick={toggleTheme}
      disabled={!hydrated}
      aria-label={isDark ? "Switch to light theme" : "Switch to dark theme"}
      title={isDark ? "Light mode" : "Dark mode"}
      className="relative overflow-hidden disabled:cursor-wait"
    >
      <MdWbSunny
        className={`absolute h-[1.15rem] w-[1.15rem] text-asquare-primary-300 transition-all duration-300 ${
          isDark
            ? "scale-100 rotate-0 opacity-100"
            : "scale-50 rotate-90 opacity-0"
        }`}
        aria-hidden
      />
      <MdDarkMode
        className={`absolute h-[1.15rem] w-[1.15rem] text-asquare-primary-300 transition-all duration-300 ${
          isDark
            ? "scale-50 -rotate-90 opacity-0"
            : "scale-100 rotate-0 opacity-100"
        }`}
        aria-hidden
      />
    </IconButton>
  );
}
