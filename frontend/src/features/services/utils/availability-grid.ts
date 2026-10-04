import type { DayRange } from "./website-form";

/** The calendar paints in half-hour steps. */
export const SLOT_MINUTES = 30;
export const SLOTS_PER_DAY = (24 * 60) / SLOT_MINUTES;
/** The server takes HH:mm only, so "midnight at the end of the day" is written 23:59. */
const END_OF_DAY = 24 * 60;

export function toMinutes(time: string): number {
  const [h, m] = time.split(":").map(Number);
  const minutes = h * 60 + m;
  return minutes >= END_OF_DAY - 1 ? END_OF_DAY : minutes;
}

export function toTime(minutes: number): string {
  if (minutes >= END_OF_DAY) return "23:59";
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  return `${String(h).padStart(2, "0")}:${String(m).padStart(2, "0")}`;
}

/** Which half-hour slots of a day are open (a slot counts when a range covers all of it). */
export function daySlots(ranges: readonly DayRange[]): boolean[] {
  const slots = Array<boolean>(SLOTS_PER_DAY).fill(false);
  for (const range of ranges) {
    const start = toMinutes(range.start);
    const end = toMinutes(range.end);
    for (let slot = 0; slot < SLOTS_PER_DAY; slot++) {
      const from = slot * SLOT_MINUTES;
      if (from >= start && from + SLOT_MINUTES <= end) slots[slot] = true;
    }
  }
  return slots;
}

/** Adjacent open slots become one range. */
export function slotsToRanges(slots: readonly boolean[]): DayRange[] {
  const ranges: DayRange[] = [];
  let openedAt: number | null = null;
  for (let slot = 0; slot <= slots.length; slot++) {
    const open = slot < slots.length && slots[slot];
    if (open && openedAt === null) openedAt = slot;
    if (!open && openedAt !== null) {
      ranges.push({
        start: toTime(openedAt * SLOT_MINUTES),
        end: toTime(slot * SLOT_MINUTES),
      });
      openedAt = null;
    }
  }
  return ranges;
}

export type PaintMode = "open" | "close";

/**
 * The days after painting (or erasing) some slots, starting from `base`. Days that no cell touched keep their ranges
 * exactly as they were, so a schedule with minute-precise hours is not rounded until someone edits that day.
 */
export function paintSlots(
  base: readonly DayRange[][],
  cells: ReadonlySet<string>,
  mode: PaintMode,
): DayRange[][] {
  const touched = new Map<number, number[]>();
  for (const cell of cells) {
    const [day, slot] = cell.split(":").map(Number);
    touched.set(day, [...(touched.get(day) ?? []), slot]);
  }
  return base.map((ranges, day) => {
    const slots = touched.get(day);
    if (!slots) return ranges;
    const open = daySlots(ranges);
    for (const slot of slots) open[slot] = mode === "open";
    return slotsToRanges(open);
  });
}

export const cellKey = (day: number, slot: number) => `${day}:${slot}`;

/** The rows to show: 06:00-22:00 by default, widened to include every open hour, or the whole day. */
export function visibleHours(
  days: readonly DayRange[][],
  showAll: boolean,
): { from: number; to: number } {
  if (showAll) return { from: 0, to: 24 };
  let from = 6;
  let to = 22;
  for (const ranges of days) {
    for (const range of ranges) {
      from = Math.min(from, Math.floor(toMinutes(range.start) / 60));
      to = Math.max(to, Math.ceil(toMinutes(range.end) / 60));
    }
  }
  return { from, to };
}

/** Open time in a day, in hours ("8h", "7.5h"), for the column header. */
export function openHours(ranges: readonly DayRange[]): number {
  return ranges.reduce(
    (sum, range) => sum + Math.max(0, toMinutes(range.end) - toMinutes(range.start)) / 60,
    0,
  );
}

/** A weekly preset: the same hours on the given weekdays (0 = Sunday), the other days closed. */
export function presetDays(
  weekdays: readonly number[],
  range: DayRange,
): DayRange[][] {
  return Array.from({ length: 7 }, (_, day) =>
    weekdays.includes(day) ? [{ ...range }] : [],
  );
}
