import assert from "node:assert/strict";
import { test } from "node:test";
import { relativeTime } from "./relative-time.helpers";

const NOW = new Date("2026-09-26T12:00:00.000Z").getTime();
const ago = (ms: number) => new Date(NOW - ms).toISOString();
const SEC = 1000;
const MIN = 60 * SEC;
const HOUR = 60 * MIN;
const DAY = 24 * HOUR;

test("under a minute is Just now, including future timestamps", () => {
  assert.equal(relativeTime(ago(0), NOW), "Just now");
  assert.equal(relativeTime(ago(59 * SEC + 999), NOW), "Just now");
  assert.equal(relativeTime(ago(-5 * MIN), NOW), "Just now");
});

test("minutes, hours, days and weeks round down", () => {
  assert.equal(relativeTime(ago(MIN), NOW), "1m");
  assert.equal(relativeTime(ago(59.5 * MIN), NOW), "59m");
  assert.equal(relativeTime(ago(HOUR), NOW), "1h");
  assert.equal(relativeTime(ago(23.9 * HOUR), NOW), "23h");
  assert.equal(relativeTime(ago(DAY), NOW), "1d");
  assert.equal(relativeTime(ago(6.9 * DAY), NOW), "6d");
  assert.equal(relativeTime(ago(7 * DAY), NOW), "1w");
  assert.equal(relativeTime(ago(27.9 * DAY), NOW), "3w");
});

test("four weeks or more becomes a date, with the year only when it differs", () => {
  const sameYear = new Date(NOW - 28 * DAY);
  assert.match(
    relativeTime(sameYear.toISOString(), NOW),
    /^[A-Z][a-z]{2} \d{1,2}$/,
  );
  assert.equal(relativeTime("2025-03-04T12:00:00.000Z", NOW), "Mar 4, 2025");
});

test("an unparseable timestamp gives an empty string", () => {
  assert.equal(relativeTime("not a date", NOW), "");
});
