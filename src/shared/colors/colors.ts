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
    className: "bg-brand-500",
  },
  events: {
    hex: "#d9773c",
    className: "bg-orange-500",
  },
} as const;

export const STATUS_COLORS = {
  slate: "bg-slate-100 text-slate-600",
  teal: "bg-brand-50 text-brand-700",
  amber: "bg-amber-50 text-amber-700",
  red: "bg-red-50 text-red-700",
  violet: "bg-violet-50 text-violet-700",
  green: "bg-brand-50 text-brand-700",
} as const;

export type DepartmentColorKey = keyof typeof DEPARTMENT_COLORS;
