import assert from "node:assert/strict";
import test from "node:test";
import {
  rankSearchItems,
  searchItemKey,
} from "./workspace-search.helpers";
import type { SearchItem } from "../types";

const item = (
  id: string,
  type: SearchItem["type"],
  name: string,
): SearchItem => ({ id, type, name, href: `/${type.toLowerCase()}/${id}` });

test("rankSearchItems prefers full-name and word-prefix matches", () => {
  const results = rankSearchItems(
    [
      item("1", "Task", "Review client portal"),
      item("2", "Project", "Portal redesign"),
      item("3", "Meeting", "Client portal review"),
    ],
    "portal",
  );

  assert.deepEqual(
    results.map((result) => result.id),
    ["2", "3", "1"],
  );
});

test("rankSearchItems deduplicates by resource kind and id", () => {
  const results = rankSearchItems(
    [
      item("same", "Task", "Launch task"),
      item("same", "Task", "Launch task updated"),
      item("same", "Project", "Launch project"),
    ],
    "launch",
  );

  assert.equal(results.length, 2);
  assert.deepEqual(
    results.map(searchItemKey),
    ["Project:same", "Task:same"],
  );
});

test("rankSearchItems requires two non-whitespace characters and honors its limit", () => {
  assert.deepEqual(rankSearchItems([item("1", "Task", "Alpha")], " a "), []);
  assert.equal(
    rankSearchItems(
      [item("1", "Task", "Alpha"), item("2", "Task", "Alpine")],
      "al",
      1,
    ).length,
    1,
  );
});
