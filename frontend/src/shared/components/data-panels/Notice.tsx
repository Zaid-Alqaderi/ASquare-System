import type { ReactNode } from "react";

const tones = {
  error: "border-red-200 bg-red-50 text-red-700",
  warning: "border-amber-200 bg-amber-50 text-amber-800",
  info: "border-brand-100 bg-brand-50 text-brand-700",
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
