import assert from "node:assert/strict";
import test from "node:test";
import {
  cellKey,
  daySlots,
  openHours,
  paintSlots,
  presetDays,
  slotsToRanges,
  toMinutes,
  toTime,
  visibleHours,
} from "./availability-grid";

const nine = { start: "09:00", end: "17:00" };

test("ranges and half-hour slots round-trip", () => {
  const ranges = [
    { start: "09:00", end: "12:30" },
    { start: "14:00", end: "17:00" },
  ];
  assert.deepEqual(slotsToRanges(daySlots(ranges)), ranges);
  assert.equal(daySlots([nine]).filter(Boolean).length, 16);
});

test("the end of the day is written 23:59 and read back as midnight", () => {
  assert.equal(toMinutes("23:59"), 1440);
  assert.equal(toTime(1440), "23:59");
  const late = [{ start: "22:00", end: "23:59" }];
  assert.deepEqual(slotsToRanges(daySlots(late)), late);
});

test("painting merges with what is open, and only the touched day changes", () => {
  const days = presetDays([1, 2], nine);
  const painted = paintSlots(days, new Set([cellKey(1, 34), cellKey(1, 35)]), "open");
  assert.deepEqual(painted[1], [{ start: "09:00", end: "18:00" }]);
  assert.equal(painted[2], days[2]);
  assert.equal(painted[0], days[0]);
});

test("erasing the middle of a range splits it", () => {
  const days = presetDays([1], nine);
  const erased = paintSlots(days, new Set([cellKey(1, 24), cellKey(1, 25)]), "close");
  assert.deepEqual(erased[1], [
    { start: "09:00", end: "12:00" },
    { start: "13:00", end: "17:00" },
  ]);
});

test("a day nobody touched keeps minute-precise hours instead of being rounded", () => {
  const days = [[{ start: "09:15", end: "16:45" }], [], [], [], [], [], []];
  const painted = paintSlots(days, new Set([cellKey(3, 20)]), "open");
  assert.equal(painted[0], days[0]);
  assert.deepEqual(painted[3], [{ start: "10:00", end: "10:30" }]);
});

test("the visible rows widen to fit every open hour, or show the whole day", () => {
  assert.deepEqual(visibleHours(presetDays([1], nine), false), { from: 6, to: 22 });
  assert.deepEqual(
    visibleHours(presetDays([1], { start: "03:00", end: "23:59" }), false),
    { from: 3, to: 24 },
  );
  assert.deepEqual(visibleHours([], true), { from: 0, to: 24 });
});

test("open hours and presets", () => {
  assert.equal(openHours([nine]), 8);
  assert.equal(openHours([{ start: "09:00", end: "12:30" }]), 3.5);
  const week = presetDays([1, 2, 3, 4, 5], nine);
  assert.equal(week.filter((d) => d.length).length, 5);
  assert.deepEqual(week[0], []);
});
