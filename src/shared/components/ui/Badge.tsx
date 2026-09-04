import { ReactNode } from "react";

export function Badge({
  children,
  tone = "slate",
}: {
  children: ReactNode;
  tone?: "slate" | "teal" | "amber" | "red" | "violet" | "green";
}) {
  const map = {
    slate: "bg-slate-100 text-slate-600",
    teal: "bg-brand-50 text-brand-700",
    amber: "bg-amber-50 text-amber-700",
    red: "bg-red-50 text-red-700",
    violet: "bg-violet-50 text-violet-700",
    green: "bg-brand-50 text-brand-700",
  };
  return (
    <span
      className={
        "inline-flex rounded-full px-2.5 py-1 text-[11px] font-semibold " +
        map[tone]
      }
    >
      {children}
    </span>
  );
}
