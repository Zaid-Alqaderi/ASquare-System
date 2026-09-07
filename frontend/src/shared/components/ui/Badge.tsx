import { ReactNode } from "react";

export function Badge({
  children,
  tone = "slate",
}: {
  children: ReactNode;
  tone?: "slate" | "teal" | "amber" | "red" | "violet" | "green";
}) {
  const map = {
    slate: "bg-asquare-muted text-muted",
    teal: "bg-asquare-muted text-asquare-primary",
    amber: "bg-amber-50 text-amber-700",
    red: "bg-asquare-destructive/10 text-asquare-destructive",
    violet: "bg-asquare-muted text-asquare-accent",
    green: "bg-asquare-success/10 text-asquare-success",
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
