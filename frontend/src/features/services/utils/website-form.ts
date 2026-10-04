import type {
  WebsiteAvailabilityWindow,
  WebsiteSettings,
  WebsiteSettingsInput,
} from "@/shared/lib/api/types/website.types";

/** Sunday first, matching the schedule's `dayOfWeek` (0 = Sunday). */
export const WEEKDAYS = [
  "Sunday",
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
  "Saturday",
] as const;

export const MAX_SOCIAL_LINKS = 12;
export const MAX_WINDOWS = 28;
export const METADATA_DESCRIPTION_MAX = 500;
export const BOOKING_HORIZON_MIN = 1;
export const BOOKING_HORIZON_MAX = 90;

export interface DayRange {
  start: string;
  end: string;
}

export interface SocialLinkRow {
  platform: string;
  url: string;
}

/** The form state: text as strings ('' means "not set"), the schedule as up to N ranges per weekday. */
export interface WebsiteDraft {
  metadataDescription: string;
  allowSubmissions: boolean;
  allowMeetings: boolean;
  allowCareers: boolean;
  maintenanceMode: boolean;
  robotsIndexingEnabled: boolean;
  socialLinks: SocialLinkRow[];
  analyticsId: string;
  logoUrl: string;
  faviconUrl: string;
  timeZoneId: string;
  /** Index = day of week (0 = Sunday). An empty list means closed that day. */
  days: DayRange[][];
  /** How many days ahead, today included, the public calendar offers; a string while being typed. */
  bookingHorizonDays: string;
}

const DEFAULT_RANGE: DayRange = { start: "09:00", end: "17:00" };

export const defaultRange = (): DayRange => ({ ...DEFAULT_RANGE });

export function windowsToDays(
  windows: readonly WebsiteAvailabilityWindow[],
): DayRange[][] {
  const days: DayRange[][] = WEEKDAYS.map(() => []);
  for (const window of windows) {
    if (window.dayOfWeek >= 0 && window.dayOfWeek <= 6) {
      days[window.dayOfWeek].push({ start: window.start, end: window.end });
    }
  }
  for (const ranges of days)
    ranges.sort((a, b) => a.start.localeCompare(b.start));
  return days;
}

export function daysToWindows(
  days: readonly DayRange[][],
): WebsiteAvailabilityWindow[] {
  return days.flatMap((ranges, dayOfWeek) =>
    ranges.map((range) => ({ dayOfWeek, start: range.start, end: range.end })),
  );
}

export function toDraft(settings: WebsiteSettings): WebsiteDraft {
  return {
    metadataDescription: settings.metadataDescription ?? "",
    allowSubmissions: settings.allowSubmissions,
    allowMeetings: settings.allowMeetings,
    allowCareers: settings.allowCareers,
    maintenanceMode: settings.maintenanceMode,
    robotsIndexingEnabled: settings.robotsIndexingEnabled,
    socialLinks: Object.entries(settings.socialLinks)
      .sort(([a], [b]) => a.localeCompare(b))
      .map(([platform, url]) => ({ platform, url })),
    analyticsId: settings.analyticsId ?? "",
    logoUrl: settings.logoUrl ?? "",
    faviconUrl: settings.faviconUrl ?? "",
    timeZoneId: settings.timeZoneId,
    days: windowsToDays(settings.availabilityWindows),
    bookingHorizonDays: String(settings.bookingHorizonDays),
  };
}

const orNull = (value: string) => (value.trim() === "" ? null : value.trim());

export function toInput(
  draft: WebsiteDraft,
  expectedRowVersion: string,
): WebsiteSettingsInput {
  const socialLinks: Record<string, string> = {};
  for (const row of draft.socialLinks) {
    const platform = row.platform.trim().toLowerCase();
    const url = row.url.trim();
    if (platform !== "" || url !== "") socialLinks[platform] = url;
  }

  return {
    metadataDescription: orNull(draft.metadataDescription),
    allowSubmissions: draft.allowSubmissions,
    allowMeetings: draft.allowMeetings,
    allowCareers: draft.allowCareers,
    maintenanceMode: draft.maintenanceMode,
    socialLinks,
    analyticsId: orNull(draft.analyticsId),
    robotsIndexingEnabled: draft.robotsIndexingEnabled,
    logoUrl: orNull(draft.logoUrl),
    faviconUrl: orNull(draft.faviconUrl),
    timeZoneId: draft.timeZoneId.trim(),
    availabilityWindows: daysToWindows(draft.days),
    bookingHorizonDays: Number(draft.bookingHorizonDays.trim()),
    expectedRowVersion,
  };
}

/** True when saving the draft would change anything. Compared through the API shape so formatting-only edits do not count. */
export function isDirty(draft: WebsiteDraft, saved: WebsiteSettings): boolean {
  const { expectedRowVersion: _draftVersion, ...next } = toInput(
    draft,
    saved.rowVersion,
  );
  const {
    rowVersion: _savedVersion,
    updatedAt: _updatedAt,
    ...current
  } = saved;
  void _draftVersion;
  void _savedVersion;
  void _updatedAt;
  return JSON.stringify(normalize(next)) !== JSON.stringify(normalize(current));
}

function normalize(value: unknown): unknown {
  if (Array.isArray(value)) return value.map(normalize);
  if (value && typeof value === "object") {
    return Object.fromEntries(
      Object.entries(value as Record<string, unknown>)
        .sort(([a], [b]) => a.localeCompare(b))
        .map(([key, item]) => [key, normalize(item)]),
    );
  }
  return value;
}

const TIME = /^([01]\d|2[0-3]):[0-5]\d$/;
const ANALYTICS_ID = /^[A-Za-z0-9._-]{1,64}$/;
const PLATFORM = /^[a-z0-9][a-z0-9_-]{0,31}$/;

function validHttpUrl(value: string): boolean {
  try {
    const url = new URL(value);
    return (
      (url.protocol === "http:" || url.protocol === "https:") &&
      !url.username &&
      !url.password
    );
  } catch {
    return false;
  }
}

/** Same rule as the server: an absolute http(s) URL, or (for images) a path on the public site. */
function validAssetUrl(value: string): boolean {
  return (
    (value.startsWith("/") && !value.startsWith("//") && !/\s/.test(value)) ||
    validHttpUrl(value)
  );
}

/** Problems the server would also refuse, found early so the person can fix them before saving. Empty when fine. */
export function validateDraft(draft: WebsiteDraft): string[] {
  const problems: string[] = [];
  const description = draft.metadataDescription.trim();
  if (description.length > METADATA_DESCRIPTION_MAX) {
    problems.push(
      `The metadata description is limited to ${METADATA_DESCRIPTION_MAX} characters.`,
    );
  }
  for (const [label, value] of [
    ["logo", draft.logoUrl],
    ["favicon", draft.faviconUrl],
  ] as const) {
    if (value.trim() !== "" && !validAssetUrl(value.trim())) {
      problems.push(
        `The ${label} must be an http(s) URL or a path starting with /.`,
      );
    }
  }
  if (
    draft.analyticsId.trim() !== "" &&
    !ANALYTICS_ID.test(draft.analyticsId.trim())
  ) {
    problems.push(
      "The analytics ID may only contain letters, digits, dots, dashes and underscores.",
    );
  }
  if (draft.timeZoneId.trim() === "") {
    problems.push("Choose a time zone for the availability schedule.");
  }
  const horizon = Number(draft.bookingHorizonDays.trim());
  if (
    !Number.isInteger(horizon) ||
    horizon < BOOKING_HORIZON_MIN ||
    horizon > BOOKING_HORIZON_MAX
  ) {
    problems.push(
      `Bookable days ahead must be a whole number from ${BOOKING_HORIZON_MIN} to ${BOOKING_HORIZON_MAX}.`,
    );
  }

  if (draft.socialLinks.length > MAX_SOCIAL_LINKS) {
    problems.push(`At most ${MAX_SOCIAL_LINKS} social links are allowed.`);
  }
  const seen = new Set<string>();
  for (const row of draft.socialLinks) {
    const platform = row.platform.trim().toLowerCase();
    if (platform === "" && row.url.trim() === "") continue;
    if (!PLATFORM.test(platform)) {
      problems.push(
        `"${row.platform}" is not a valid platform name (lowercase letters, digits, - and _).`,
      );
    } else if (seen.has(platform)) {
      problems.push(`The ${platform} link appears twice.`);
    }
    seen.add(platform);
    if (!validHttpUrl(row.url.trim())) {
      problems.push(
        `The ${platform || "social"} link must be an absolute http(s) URL.`,
      );
    }
  }

  let windowCount = 0;
  draft.days.forEach((ranges, day) => {
    windowCount += ranges.length;
    const sorted = [...ranges].sort((a, b) => a.start.localeCompare(b.start));
    sorted.forEach((range, index) => {
      if (!TIME.test(range.start) || !TIME.test(range.end)) {
        problems.push(`${WEEKDAYS[day]}: enter times as HH:mm.`);
      } else if (range.end <= range.start) {
        problems.push(`${WEEKDAYS[day]}: each range must end after it starts.`);
      } else if (
        index > 0 &&
        TIME.test(sorted[index - 1].end) &&
        range.start < sorted[index - 1].end
      ) {
        problems.push(`${WEEKDAYS[day]}: ranges must not overlap.`);
      }
    });
  });
  if (windowCount > MAX_WINDOWS) {
    problems.push(`At most ${MAX_WINDOWS} availability ranges are allowed.`);
  }

  return problems;
}

/** A one-line summary of the schedule, e.g. "Mon-Fri 09:00-17:00", for the panel header. */
export function summarizeSchedule(days: readonly DayRange[][]): string {
  const open = days
    .map((ranges, day) => ({ day, ranges }))
    .filter((entry) => entry.ranges.length > 0);
  if (open.length === 0) return "No open hours";

  const label = (day: number) => WEEKDAYS[day].slice(0, 3);
  const key = (ranges: DayRange[]) =>
    ranges.map((r) => `${r.start}-${r.end}`).join(", ");
  const groups: { first: number; last: number; text: string }[] = [];
  for (const { day, ranges } of open) {
    const previous = groups[groups.length - 1];
    if (previous && previous.last === day - 1 && previous.text === key(ranges))
      previous.last = day;
    else groups.push({ first: day, last: day, text: key(ranges) });
  }
  return groups
    .map(
      (g) =>
        `${g.first === g.last ? label(g.first) : `${label(g.first)}-${label(g.last)}`} ${g.text}`,
    )
    .join(" · ");
}
