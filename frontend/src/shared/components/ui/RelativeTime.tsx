"use client";

import { relativeTime } from "@/shared/helpers/relative-time.helpers";
import { useNow } from "@/shared/hooks/useNow";

/** "Just now" / "5m" / "3h" ... that advances by itself. The exact time is only in the hover tooltip. */
export function RelativeTime({
  iso,
  className,
}: {
  iso: string;
  className?: string;
}) {
  const now = useNow();
  const exact = new Date(iso);
  return (
    <time
      dateTime={iso}
      className={className}
      title={Number.isNaN(exact.getTime()) ? undefined : exact.toLocaleString()}
      suppressHydrationWarning
    >
      {relativeTime(iso, now)}
    </time>
  );
}
