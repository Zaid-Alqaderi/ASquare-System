import assert from "node:assert/strict";
import { test } from "node:test";
import { collectPages } from "./pagination";

test("collectPages returns a single page when it already covers totalCount", async () => {
  let calls = 0;
  const result = await collectPages(async () => {
    calls += 1;
    return { items: [1, 2, 3], totalCount: 3 };
  }, 5);
  assert.deepEqual(result, { items: [1, 2, 3], truncated: false });
  assert.equal(calls, 1);
});

test("collectPages walks pages in order until totalCount is reached", async () => {
  const pages: number[] = [];
  const result = await collectPages(async (page) => {
    pages.push(page);
    if (page < 3) return { items: [page], totalCount: 3 };
    return { items: [page], totalCount: 3 };
  }, 10);
  assert.deepEqual(result, { items: [1, 2, 3], truncated: false });
  assert.deepEqual(pages, [1, 2, 3]);
});

test("collectPages reports truncated once maxPages is exhausted without reaching totalCount", async () => {
  const result = await collectPages(async () => ({ items: [1], totalCount: 1000 }), 4);
  assert.equal(result.truncated, true);
  assert.equal(result.items.length, 4);
});

test("collectPages stops early on an empty page even if totalCount was not reached", async () => {
  let calls = 0;
  const result = await collectPages(async (page) => {
    calls += 1;
    if (page === 1) return { items: [1, 2], totalCount: 10 };
    return { items: [], totalCount: 10 };
  }, 20);
  assert.deepEqual(result, { items: [1, 2], truncated: true });
  assert.equal(calls, 2);
});

test("collectPages respects a caller-specific maxPages independent of any other caller", async () => {
  const result = await collectPages(async () => ({ items: Array.from({ length: 100 }, (_, i) => i), totalCount: 5000 }), 20);
  assert.equal(result.truncated, true);
  assert.equal(result.items.length, 2000);
});
