import type { Config } from "tailwindcss";

const config: Config = {
  content: ["./src/**/*.{ts,tsx}"],
  darkMode: "class",
  theme: {
    extend: {
      colors: {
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
      },
      boxShadow: {
        card: "var(--shadow-card)",
      },
      fontFamily: {
        heading: ["var(--font-lexend)", "system-ui", "sans-serif"],
        body: ["var(--font-source-sans)", "system-ui", "sans-serif"],
      },
    },
  },
  plugins: [],
};

export default config;
