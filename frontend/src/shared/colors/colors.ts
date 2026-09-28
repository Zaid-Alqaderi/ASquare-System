export const THEME_COLORS = {
  light: {
    background: "#f7f8f6",
    surface: "#ffffff",
    text: "#18232f",
    mutedText: "#64748b",
    border: "#e2e8f0",
    accent: "#1e0f72",
  },
  dark: {
    background: "#020817",
    surface: "#0f172a",
    text: "#e2e8f0",
    mutedText: "#cbd5e1",
    border: "#1f2937",
    accent: "#d4caff",
  },
} as const;

export const DEPARTMENT_COLORS = {
  marketing: {
    hex: "#6d5bd0",
    className: "bg-violet-500",
  },
  it: {
    hex: "#5c18ef",
    className: "bg-asquare-primary",
  },
  events: {
    hex: "#d9773c",
    className: "bg-orange-500",
  },
} as const;

export const STATUS_COLORS = {
  slate: "bg-asquare-muted text-muted",
  teal: "bg-asquare-primary/10 text-asquare-accent",
  amber: "bg-asquare-warning/10 text-asquare-warning",
  red: "bg-asquare-destructive/10 text-asquare-destructive",
  violet: "bg-asquare-accent/10 text-asquare-accent",
  green: "bg-asquare-success/10 text-asquare-success",
} as const;

export type DepartmentColorKey = keyof typeof DEPARTMENT_COLORS;
