import { ReactNode } from "react";

export type BadgeTone = "slate" | "teal" | "amber" | "red" | "violet" | "green";

const TONES: Record<BadgeTone, { badge: string; dot: string }> = {
  slate: { badge: "bg-asquare-muted text-muted", dot: "bg-subtle" },
  teal: {
    badge: "bg-asquare-muted text-asquare-primary",
    dot: "bg-asquare-primary",
  },
  amber: {
    badge: "bg-asquare-warning/15 text-asquare-warning",
    dot: "bg-asquare-warning",
  },
  red: {
    badge: "bg-asquare-destructive/10 text-asquare-destructive",
    dot: "bg-asquare-destructive",
  },
  violet: {
    badge: "bg-asquare-muted text-asquare-accent",
    dot: "bg-asquare-accent",
  },
  green: {
    badge: "bg-asquare-success/10 text-asquare-success",
    dot: "bg-asquare-success",
  },
};

export function Badge({
  children,
  tone = "slate",
  dot = false,
}: {
  children: ReactNode;
  tone?: BadgeTone;
  /** Adds a leading status dot so state is not conveyed by colour alone. */
  dot?: boolean;
}) {
  const { badge, dot: dotColor } = TONES[tone];
  return (
    <span
      className={
        "inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-2.5 py-1 text-[11px] font-semibold " +
        badge
      }
    >
      {dot && (
        <span aria-hidden className={"h-1.5 w-1.5 rounded-full " + dotColor} />
      )}
      {children}
    </span>
  );
}
