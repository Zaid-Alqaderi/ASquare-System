"use client";

import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent,
  type PointerEvent,
} from "react";
import { WEBSITES_CONTENT } from "@/features/services/content";
import {
  SLOT_MINUTES,
  cellKey,
  daySlots,
  openHours,
  paintSlots,
  toMinutes,
  toTime,
  visibleHours,
  type PaintMode,
} from "@/features/services/utils/availability-grid";
import { WEEKDAYS, type DayRange } from "@/features/services/utils/website-form";

const copy = WEBSITES_CONTENT.availability;

/** Height of one half-hour row, in px. */
const ROW = 22;

/** Minimum width of the 7-day grid (label column + 7 day columns) so each day stays readable instead of shrinking on narrow screens. */
const GRID_MIN_WIDTH = "48rem";
const SLOTS_PER_HOUR = 60 / SLOT_MINUTES;

const hourLabel = (hour: number) => `${String(hour % 24).padStart(2, "0")}:00`;

type Cell = { day: number; slot: number };

/**
 * The weekly schedule as a calendar: days across, hours down. Drag over empty time to open it, over open time to close
 * it (touch and mouse); arrow keys and Space do the same from the keyboard. Open time is drawn from the real ranges, so
 * hours that are not on a half-hour still show exactly.
 */
export function WeeklyCalendar({
  days,
  showAllHours,
  onChange,
}: {
  days: readonly DayRange[][];
  showAllHours: boolean;
  onChange: (days: DayRange[][]) => void;
}) {
  const { from, to } = useMemo(
    () => visibleHours(days, showAllHours),
    [days, showAllHours],
  );
  const firstSlot = from * SLOTS_PER_HOUR;
  const slotCount = (to - from) * SLOTS_PER_HOUR;
  const gridRef = useRef<HTMLDivElement>(null);
  const scrollRef = useRef<HTMLDivElement>(null);

  const drag = useRef<{
    mode: PaintMode;
    base: DayRange[][];
    cells: Set<string>;
    last: Cell;
  } | null>(null);
  const [cursor, setCursor] = useState<Cell | null>(null);

  // Show the working day first instead of the small hours.
  useEffect(() => {
    const el = scrollRef.current;
    if (!el) return;
    const earliest = days
      .flat()
      .reduce((min, r) => Math.min(min, toMinutes(r.start)), 8 * 60);
    el.scrollTop = Math.max(0, (earliest / 60 - from - 1) * SLOTS_PER_HOUR * ROW);
    // Only when the visible window changes, not on every paint.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [from, to]);

  const cellAt = useCallback(
    (event: PointerEvent): Cell | null => {
      const rect = gridRef.current?.getBoundingClientRect();
      if (!rect) return null;
      const day = Math.floor(((event.clientX - rect.left) / rect.width) * 7);
      const row = Math.floor((event.clientY - rect.top) / ROW);
      if (day < 0 || day > 6 || row < 0 || row >= slotCount) return null;
      return { day, slot: firstSlot + row };
    },
    [firstSlot, slotCount],
  );

  const isOpen = (cell: Cell) => daySlots(days[cell.day])[cell.slot];

  const applyDrag = () => {
    const state = drag.current;
    if (state) onChange(paintSlots(state.base, state.cells, state.mode));
  };

  const onPointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (event.button !== 0) return;
    const cell = cellAt(event);
    if (!cell) return;
    event.currentTarget.setPointerCapture(event.pointerId);
    drag.current = {
      // Starting on open time erases; starting on empty time paints.
      mode: isOpen(cell) ? "close" : "open",
      base: days as DayRange[][],
      cells: new Set([cellKey(cell.day, cell.slot)]),
      last: cell,
    };
    setCursor(cell);
    applyDrag();
  };

  const onPointerMove = (event: PointerEvent<HTMLDivElement>) => {
    const cell = cellAt(event);
    if (!cell) return;
    const state = drag.current;
    if (!state) return;
    if (state.cells.has(cellKey(cell.day, cell.slot))) return;
    // A fast drag can skip rows: fill the gap in this column so no slot is left out.
    const [a, b] =
      state.last.day === cell.day
        ? [Math.min(state.last.slot, cell.slot), Math.max(state.last.slot, cell.slot)]
        : [cell.slot, cell.slot];
    for (let slot = a; slot <= b; slot++) state.cells.add(cellKey(cell.day, slot));
    state.last = cell;
    setCursor(cell);
    applyDrag();
  };

  const endDrag = () => {
    drag.current = null;
  };

  const onKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    const current = cursor ?? { day: 1, slot: firstSlot + 3 * SLOTS_PER_HOUR };
    const move = (day: number, slot: number) => {
      event.preventDefault();
      setCursor({
        day: Math.min(6, Math.max(0, day)),
        slot: Math.min(firstSlot + slotCount - 1, Math.max(firstSlot, slot)),
      });
    };
    switch (event.key) {
      case "ArrowLeft":
        return move(current.day - 1, current.slot);
      case "ArrowRight":
        return move(current.day + 1, current.slot);
      case "ArrowUp":
        return move(current.day, current.slot - 1);
      case "ArrowDown":
        return move(current.day, current.slot + 1);
      case " ":
      case "Enter":
        event.preventDefault();
        setCursor(current);
        onChange(
          paintSlots(
            days as DayRange[][],
            new Set([cellKey(current.day, current.slot)]),
            isOpen(current) ? "close" : "open",
          ),
        );
    }
  };

  const hours = Array.from({ length: to - from }, (_, i) => from + i);
  const focusLabel = cursor
    ? `${WEEKDAYS[cursor.day]} ${toTime(cursor.slot * SLOT_MINUTES)}, ${isOpen(cursor) ? copy.open : copy.closed}`
    : "";

  return (
    <div className="overflow-hidden rounded-lg border border-asquare-border">
      <div className="overflow-x-auto">
        <div style={{ minWidth: GRID_MIN_WIDTH }}>
          <div className="grid grid-cols-[3.5rem_repeat(7,minmax(0,1fr))] border-b border-asquare-border bg-asquare-muted/40">
            <span />
            {WEEKDAYS.map((name, day) => {
              const total = openHours(days[day]);
              return (
                <div
                  key={name}
                  className="px-1 py-3 text-center"
                  data-testid={`website-day-${day}`}
                >
                  <p className="text-sm font-semibold text-primary">{name}</p>
                  <p className="text-[11px] text-subtle">
                    {total === 0 ? copy.closed : `${Number(total.toFixed(1))}h`}
                  </p>
                </div>
              );
            })}
          </div>

          <div ref={scrollRef} className="max-h-[36rem] overflow-y-auto">
            <div className="grid grid-cols-[3.5rem_minmax(0,1fr)]">
              <div aria-hidden>
                {hours.map((hour) => (
                  <div
                    key={hour}
                    className="pr-2 text-right text-[11px] leading-none text-subtle"
                    style={{ height: ROW * SLOTS_PER_HOUR }}
                  >
                    <span className="relative -top-1.5">
                      {hourLabel(hour)}
                    </span>
                  </div>
                ))}
              </div>

              <div
                ref={gridRef}
                role="application"
                tabIndex={0}
                aria-label={copy.gridLabel}
                aria-describedby="website-schedule-help"
                data-testid="website-schedule"
                className="relative cursor-crosshair select-none border-l border-asquare-border outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary"
                style={{
                  height: slotCount * ROW,
                  touchAction: "none",
                  backgroundImage:
                    "linear-gradient(to right, var(--asquare-border, #e5e7eb) 1px, transparent 1px), linear-gradient(to bottom, var(--asquare-border, #e5e7eb) 1px, transparent 1px)",
                  backgroundSize: `calc(100% / 7) 100%, 100% ${ROW * SLOTS_PER_HOUR}px`,
                }}
                onPointerDown={onPointerDown}
                onPointerMove={onPointerMove}
                onPointerUp={endDrag}
                onPointerCancel={endDrag}
                onKeyDown={onKeyDown}
                onBlur={() => setCursor(null)}
              >
                {days.map((ranges, day) =>
                  ranges.map((range, index) => {
                    const start = Math.max(toMinutes(range.start), from * 60);
                    const end = Math.min(toMinutes(range.end), to * 60);
                    if (end <= start) return null;
                    const height = ((end - start) / SLOT_MINUTES) * ROW;
                    return (
                      <div
                        key={`${day}-${index}`}
                        className="pointer-events-none absolute overflow-hidden rounded-md border border-asquare-primary/60 bg-asquare-primary/20 px-1 py-0.5 text-[11px] font-medium leading-tight text-asquare-primary"
                        style={{
                          left: `calc(${day} * 100% / 7 + 2px)`,
                          width: "calc(100% / 7 - 4px)",
                          top: ((start - from * 60) / SLOT_MINUTES) * ROW,
                          height,
                        }}
                      >
                        {height >= ROW * 2 ? (
                          <span className="hidden lg:inline">
                            {range.start} – {range.end}
                          </span>
                        ) : null}
                      </div>
                    );
                  }),
                )}

                {cursor &&
                cursor.slot >= firstSlot &&
                cursor.slot < firstSlot + slotCount ? (
                  <div
                    aria-hidden
                    className="pointer-events-none absolute rounded-sm ring-2 ring-asquare-primary"
                    style={{
                      left: `calc(${cursor.day} * 100% / 7)`,
                      width: "calc(100% / 7)",
                      top: (cursor.slot - firstSlot) * ROW,
                      height: ROW,
                    }}
                  />
                ) : null}
              </div>
            </div>
          </div>
        </div>
      </div>

      <p
        id="website-schedule-help"
        className="border-t border-asquare-border px-3 py-2 text-[11px] text-subtle"
      >
        {copy.gridHelp}
      </p>
      <p className="sr-only" aria-live="polite">
        {focusLabel}
      </p>
    </div>
  );
}
