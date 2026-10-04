import assert from "node:assert/strict";
import { test } from "node:test";
import type { WebsiteSettings } from "../../../shared/lib/api/types/website.types";
import {
  daysToWindows,
  isDirty,
  summarizeSchedule,
  toDraft,
  toInput,
  validateDraft,
  windowsToDays,
} from "./website-form";

const settings = (over: Partial<WebsiteSettings> = {}): WebsiteSettings => ({
  metadataDescription: "About us",
  allowSubmissions: true,
  allowMeetings: true,
  allowCareers: false,
  maintenanceMode: false,
  socialLinks: { instagram: "https://instagram.com/asquare" },
  analyticsId: null,
  robotsIndexingEnabled: true,
  logoUrl: null,
  faviconUrl: null,
  timeZoneId: "Asia/Amman",
  availabilityWindows: [
    { dayOfWeek: 1, start: "09:00", end: "17:00" },
    { dayOfWeek: 2, start: "09:00", end: "17:00" },
  ],
  bookingHorizonDays: 7,
  rowVersion: "22222222-2222-4222-8222-222222222222",
  updatedAt: "2026-09-27T10:00:00Z",
  ...over,
});

test("a saved schedule round-trips through the per-day editor", () => {
  const windows = [
    { dayOfWeek: 0, start: "13:00", end: "17:00" },
    { dayOfWeek: 0, start: "09:00", end: "12:00" },
    { dayOfWeek: 4, start: "09:00", end: "17:00" },
  ];
  const days = windowsToDays(windows);
  assert.equal(days[0].length, 2);
  assert.deepEqual(
    days[0][0],
    { start: "09:00", end: "12:00" },
    "ranges are kept in time order",
  );
  assert.deepEqual(days[1], []);
  assert.deepEqual(
    daysToWindows(days).map((w) => [w.dayOfWeek, w.start]),
    [
      [0, "09:00"],
      [0, "13:00"],
      [4, "09:00"],
    ],
  );
});

test("the draft turns blanks into nulls and keeps the row version for the save", () => {
  const draft = toDraft(settings());
  draft.metadataDescription = "   ";
  draft.analyticsId = "";
  const input = toInput(draft, "v1");
  assert.equal(input.metadataDescription, null);
  assert.equal(input.analyticsId, null);
  assert.equal(input.expectedRowVersion, "v1");
  assert.deepEqual(input.socialLinks, {
    instagram: "https://instagram.com/asquare",
  });
});

test("nothing is dirty until something actually changes, and formatting-only edits do not count", () => {
  const saved = settings();
  const draft = toDraft(saved);
  assert.equal(isDirty(draft, saved), false);
  draft.metadataDescription = "  About us  ";
  assert.equal(
    isDirty(draft, saved),
    false,
    "surrounding whitespace is not a change",
  );
  draft.allowCareers = true;
  assert.equal(isDirty(draft, saved), true);
});

test("adding an empty social row is not a change, and a filled one is", () => {
  const saved = settings();
  const draft = toDraft(saved);
  draft.socialLinks.push({ platform: "", url: "" });
  assert.equal(isDirty(draft, saved), false);
  draft.socialLinks[1] = {
    platform: "LinkedIn",
    url: "https://linkedin.com/company/asquare",
  };
  assert.equal(isDirty(draft, saved), true);
  assert.equal(
    toInput(draft, "v").socialLinks.linkedin,
    "https://linkedin.com/company/asquare",
  );
});

test("validation catches what the server would refuse", () => {
  const draft = toDraft(settings());
  assert.deepEqual(validateDraft(draft), []);

  draft.logoUrl = "//evil.example/logo.png";
  draft.analyticsId = "bad id!";
  draft.socialLinks.push({ platform: "Face Book", url: "https://x" });
  draft.days[1] = [
    { start: "09:00", end: "12:00" },
    { start: "11:00", end: "13:00" },
  ];
  draft.days[2] = [{ start: "17:00", end: "09:00" }];
  const problems = validateDraft(draft).join("\n");
  assert.match(problems, /logo/);
  assert.match(problems, /analytics ID/);
  assert.match(problems, /not a valid platform name/);
  assert.match(problems, /Monday: ranges must not overlap/);
  assert.match(problems, /Tuesday: each range must end after it starts/);
});

test("bookable days ahead is saved as a number and must be 1 to 90", () => {
  const draft = toDraft(settings({ bookingHorizonDays: 14 }));
  assert.equal(draft.bookingHorizonDays, "14");
  assert.equal(toInput(draft, "v").bookingHorizonDays, 14);

  for (const bad of ["0", "91", "2.5", ""]) {
    draft.bookingHorizonDays = bad;
    assert.match(validateDraft(draft).join("\n"), /Bookable days ahead/);
  }
});

test("a path on the public site is a valid logo or favicon", () => {
  const draft = toDraft(settings());
  draft.logoUrl = "/brand/logo.svg";
  draft.faviconUrl = "https://cdn.example.test/favicon.ico";
  assert.deepEqual(validateDraft(draft), []);
});

test("the schedule is summarised in one line", () => {
  assert.equal(
    summarizeSchedule(
      windowsToDays(
        [1, 2, 3, 4, 5].map((dayOfWeek) => ({
          dayOfWeek,
          start: "09:00",
          end: "17:00",
        })),
      ),
    ),
    "Mon-Fri 09:00-17:00",
  );
  assert.equal(summarizeSchedule(windowsToDays([])), "No open hours");
  assert.equal(
    summarizeSchedule(
      windowsToDays([
        { dayOfWeek: 0, start: "09:00", end: "12:00" },
        { dayOfWeek: 4, start: "10:00", end: "14:00" },
      ]),
    ),
    "Sun 09:00-12:00 · Thu 10:00-14:00",
  );
});
