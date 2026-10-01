/** Formatting helpers for backend values (DateTimeOffset strings, DateOnly strings, byte counts). */

export function formatInstant(
  value: string | null | undefined,
  timeZone?: string | null,
): string {
  if (!value) return "-";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return value;
  const options: Intl.DateTimeFormatOptions = {
    year: "numeric",
    month: "short",
    day: "numeric",
    hour: "numeric",
    minute: "2-digit",
  };
  try {
    return date.toLocaleString("en-US", {
      ...options,
      ...(timeZone ? { timeZone } : {}),
    });
  } catch {
    // Unknown zone id on this runtime: fall back to the viewer's zone.
    return date.toLocaleString("en-US", options);
  }
}

/** yyyy-MM-dd -> "Sep 6, 2026" without shifting the day through a timezone conversion. */
export function formatDateOnly(value: string | null | undefined): string {
  if (!value) return "-";
  const [year, month, day] = value.split("-").map(Number);
  if (!year || !month || !day) return value;
  return new Date(year, month - 1, day).toLocaleDateString("en-US", {
    year: "numeric",
    month: "short",
    day: "numeric",
  });
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  if (bytes < 1024 * 1024 * 1024)
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  return `${(bytes / (1024 * 1024 * 1024)).toFixed(2)} GB`;
}

/** "PendingAcceptance" -> "Pending acceptance" */
export function humanize(value: string): string {
  const spaced = value.replace(/([a-z])([A-Z])/g, "$1 $2");
  return spaced.charAt(0) + spaced.slice(1).toLowerCase();
}

export function localTimeZoneId(): string {
  try {
    const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;
    return timeZone && isIanaTimeZoneId(timeZone) ? timeZone : "Etc/UTC";
  } catch {
    return "Etc/UTC";
  }
}

/** Matches the backend's IANA-only rule (bare `UTC` and Windows-style zone names are rejected). */
export function isIanaTimeZoneId(value: string): boolean {
  const timeZone = value.trim();
  if (!timeZone || timeZone === "UTC" || !timeZone.includes("/")) return false;
  try {
    new Intl.DateTimeFormat("en-US", { timeZone }).format();
    return true;
  } catch {
    return false;
  }
}

/** Value for <input type="datetime-local"> (viewer-local clock time) -> RFC 3339 instant in UTC. */
export function localInputToInstant(value: string): string {
  return new Date(value).toISOString();
}

/** RFC 3339 instant -> value for <input type="datetime-local"> in the given zone (defaults to the viewer's). */
export function instantToLocalInput(
  value: string,
  timeZone?: string | null,
): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "";
  const parts = new Intl.DateTimeFormat("en-CA", {
    ...(timeZone ? { timeZone } : {}),
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: "h23",
  }).formatToParts(date);
  const get = (type: string) =>
    parts.find((part) => part.type === type)?.value ?? "";
  return `${get("year")}-${get("month")}-${get("day")}T${get("hour")}:${get("minute")}`;
}
