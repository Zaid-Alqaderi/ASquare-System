import assert from "node:assert/strict";
import { test } from "node:test";
import {
  columnBodyId,
  findContainer,
  isPendingTaskId,
  moveCardBetweenColumns,
  resolveDrop,
  settleDrop,
  type DndColumn,
} from "./board-dnd.utils";

const board = (): DndColumn<{ id: string }>[] => [
  { id: "todo", tasks: [{ id: "a" }, { id: "b" }, { id: "c" }] },
  { id: "doing", tasks: [{ id: "d" }] },
  { id: "done", tasks: [] },
];

const ids = (columns: DndColumn<{ id: string }>[]) =>
  Object.fromEntries(columns.map((column) => [column.id, column.tasks.map((t) => t.id)]));

test("findContainer resolves cards, columns and column bodies", () => {
  const columns = board();
  assert.equal(findContainer(columns, "b"), "todo");
  assert.equal(findContainer(columns, "doing"), "doing");
  assert.equal(findContainer(columns, columnBodyId("done")), "done");
  assert.equal(findContainer(columns, columnBodyId("missing")), null);
  assert.equal(findContainer(columns, "missing"), null);
});

test("column body ids never collide with column ids", () => {
  assert.notEqual(columnBodyId("todo"), "todo");
});

test("moveCardBetweenColumns ignores same-column hovers", () => {
  const columns = board();
  assert.equal(moveCardBetweenColumns(columns, "a", "c", false), columns);
});

test("moveCardBetweenColumns inserts above or below the hovered card", () => {
  assert.deepEqual(ids(moveCardBetweenColumns(board(), "a", "d", false)), {
    todo: ["b", "c"],
    doing: ["a", "d"],
    done: [],
  });
  assert.deepEqual(ids(moveCardBetweenColumns(board(), "a", "d", true)), {
    todo: ["b", "c"],
    doing: ["d", "a"],
    done: [],
  });
});

test("moveCardBetweenColumns appends when hovering an empty column body", () => {
  assert.deepEqual(ids(moveCardBetweenColumns(board(), "b", columnBodyId("done"), false)), {
    todo: ["a", "c"],
    doing: ["d"],
    done: ["b"],
  });
});

test("settleDrop reorders within a column like arrayMove", () => {
  assert.deepEqual(ids(settleDrop(board(), "a", "c")).todo, ["b", "c", "a"]);
  assert.deepEqual(ids(settleDrop(board(), "c", "a")).todo, ["c", "a", "b"]);
  const columns = board();
  assert.equal(settleDrop(columns, "a", "d"), columns);
  assert.equal(settleDrop(columns, "a", null), columns);
});

test("resolveDrop returns null when nothing moved", () => {
  assert.equal(resolveDrop(board(), board(), "a"), null);
});

test("resolveDrop reports the target column and index among other cards", () => {
  const original = board();
  const moved = moveCardBetweenColumns(original, "a", "d", true);
  assert.deepEqual(resolveDrop(original, moved, "a"), { columnId: "doing", index: 1 });
  assert.deepEqual(resolveDrop(original, settleDrop(original, "a", "c"), "a"), {
    columnId: "todo",
    index: 2,
  });
});

test("isPendingTaskId flags optimistic placeholders", () => {
  assert.equal(isPendingTaskId("pending-123"), true);
  assert.equal(isPendingTaskId("a1b2"), false);
});
