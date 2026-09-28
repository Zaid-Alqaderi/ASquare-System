/**
 * Fractional-indexing helpers for the board's drag-and-drop. The new position is always computed on the client,
 * from the *target* column's cards in their current display order, before the PATCH call goes out — the server
 * stores whatever value it is given rather than assigning one.
 *
 * Repeated inserts into the same gap shrink it every time; this does not rebalance (a `position` renumbering pass
 * is a later concern, out of scope here).
 */
const GAP = 1024;

export function positionBefore(firstExistingPosition: number | undefined): number {
  if (firstExistingPosition === undefined) return GAP;
  return firstExistingPosition - GAP;
}

export function positionAfter(lastExistingPosition: number | undefined): number {
  if (lastExistingPosition === undefined) return GAP;
  return lastExistingPosition + GAP;
}

export function positionBetween(before: number, after: number): number {
  return (before + after) / 2;
}

/** `positions` is every OTHER card's position in the target column, in display order. `index` is where the moved
 * card should land among them (0 = first). */
export function computeDropPosition(
  positions: number[],
  index: number,
): number {
  if (positions.length === 0) return GAP;
  if (index <= 0) return positionBefore(positions[0]);
  if (index >= positions.length) {
    return positionAfter(positions[positions.length - 1]);
  }
  return positionBetween(positions[index - 1], positions[index]);
}
