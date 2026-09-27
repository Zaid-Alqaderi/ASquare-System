const MINUTE = 60_000;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;
const WEEK = 7 * DAY;

const monthDay = new Intl.DateTimeFormat("en-US", {
  month: "short",
  day: "numeric",
});
const monthDayYear = new Intl.DateTimeFormat("en-US", {
  month: "short",
  day: "numeric",
  year: "numeric",
});

/**
 * Instagram-style age of a timestamp: "Just now", "5m", "3h", "2d", "3w", then "Mar 4" (or "Mar 4, 2025" when the year
 * differs). Every unit rounds DOWN, and nothing here is a clock time. `now` is a parameter only so it can be tested.
 * A timestamp in the future (clock skew) reads as "Just now"; an unparseable one gives "".
 */
export function relativeTime(
  isoTimestamp: string,
  now: number = Date.now(),
): string {
  const then = new Date(isoTimestamp);
  if (Number.isNaN(then.getTime())) return "";

  const elapsed = now - then.getTime();
  if (elapsed < MINUTE) return "Just now";
  if (elapsed < HOUR) return `${Math.floor(elapsed / MINUTE)}m`;
  if (elapsed < DAY) return `${Math.floor(elapsed / HOUR)}h`;
  if (elapsed < WEEK) return `${Math.floor(elapsed / DAY)}d`;
  if (elapsed < 4 * WEEK) return `${Math.floor(elapsed / WEEK)}w`;

  return then.getFullYear() === new Date(now).getFullYear()
    ? monthDay.format(then)
    : monthDayYear.format(then);
}
