import { GRID_CELL_COUNT, GRID_START_OFFSET } from "./CalendarGrid.config";

/** Day numbers for every grid cell; values outside the month are blanks. */
export function buildCalendarCells(): number[] {
  return Array.from(
    { length: GRID_CELL_COUNT },
    (_, index) => index + GRID_START_OFFSET,
  );
}
