import type { ReactNode } from "react";

const tones = {
  error:
    "border-asquare-destructive/30 bg-asquare-destructive/10 text-asquare-destructive",
  warning:
    "border-asquare-warning/30 bg-asquare-warning/10 text-asquare-warning",
  info: "border-asquare-border bg-asquare-primary/10 text-asquare-accent",
} as const;

export function Notice({
  tone = "info",
  children,
  action,
}: {
  tone?: keyof typeof tones;
  children: ReactNode;
  action?: ReactNode;
}) {
  return (
    <div
      role={tone === "error" ? "alert" : "status"}
      className={`flex flex-wrap items-center justify-between gap-2 rounded-lg border px-3 py-2 text-xs ${tones[tone]}`}
    >
      <span>{children}</span>
      {action}
    </div>
  );
}
