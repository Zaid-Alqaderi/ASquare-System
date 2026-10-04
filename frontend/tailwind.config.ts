import type { Config } from "tailwindcss";

type ColorTree = { [key: string]: string | ColorTree };

/**
 * Tailwind drops opacity modifiers (e.g. `bg-asquare-muted/40`) on plain
 * `var()` colours. Wrapping each token lets `/NN` work with any token format.
 */
function withAlpha(tree: ColorTree): ColorTree {
  // Tailwind resolves colour functions at runtime; its typings only model strings.
  return Object.fromEntries(
    Object.entries(tree).map(([key, value]) => [
      key,
      typeof value === "string"
        ? ({ opacityValue }: { opacityValue?: string }) =>
            opacityValue === undefined || opacityValue === "1"
              ? value
              : `color-mix(in srgb, ${value} calc(${opacityValue} * 100%), transparent)`
        : withAlpha(value),
    ]),
  ) as unknown as ColorTree;
}

const config: Config = {
  content: ["./src/**/*.{ts,tsx}"],
  darkMode: "class",
  theme: {
    extend: {
      colors: withAlpha({
        asquare: {
          bg: "var(--asquare-bg)",
          primary: {
            DEFAULT: "var(--asquare-primary)",
            50: "var(--asquare-primary-50)",
            100: "var(--asquare-primary-100)",
            200: "var(--asquare-primary-200)",
            300: "var(--asquare-primary-300)",
            400: "var(--asquare-primary-400)",
            500: "var(--asquare-primary-500)",
            600: "var(--asquare-primary-600)",
            700: "var(--asquare-primary-700)",
            800: "var(--asquare-primary-800)",
            900: "var(--asquare-primary-900)",
            950: "var(--asquare-primary-950)",
          },
          secondary: "var(--asquare-secondary)",
          tertiary: "var(--asquare-tertiary)",
          accent: "var(--asquare-accent)",
          surface: {
            DEFAULT: "var(--asquare-surface)",
            elevated: "var(--asquare-surface-elevated)",
          },
          panel: "var(--asquare-panel)",
          soft: "var(--asquare-soft)",
          muted: "var(--asquare-muted)",
          border: {
            DEFAULT: "var(--asquare-border)",
            strong: "var(--asquare-border-strong)",
          },
          input: "var(--asquare-input)",
          ring: "var(--asquare-ring)",
          destructive: "var(--asquare-destructive)",
          success: "var(--asquare-success)",
          warning: "var(--asquare-warning)",
          selection: "var(--asquare-selection)",
        },
        primary: "var(--text-primary)",
        muted: "var(--text-muted)",
        subtle: "var(--text-subtle)",
        inverse: "var(--text-inverse)",
        on: {
          primary: "var(--text-on-primary)",
          secondary: "var(--text-on-secondary)",
          tertiary: "var(--text-on-tertiary)",
        },
      }),
      // Bare `border` / `divide-*` follow the theme instead of Tailwind's fixed light-grey default.
      borderColor: withAlpha({ DEFAULT: "var(--asquare-border)" }),
      divideColor: withAlpha({ DEFAULT: "var(--asquare-border)" }),
      boxShadow: {
        card: "var(--shadow-card)",
      },
    },
  },
  plugins: [],
};

export default config;
