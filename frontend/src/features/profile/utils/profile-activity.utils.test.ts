import assert from "node:assert/strict";
import { test } from "node:test";
import { activityLabel, relativeTime } from "./profile-activity.utils";

test("activity labels: overrides first, otherwise the code spelled out", () => {
  assert.equal(activityLabel("SignInSucceeded"), "Signed in");
  assert.equal(activityLabel("SessionFamilyRevoked"), "Signed out");
  assert.equal(activityLabel("ProfileSelfUpdated"), "Updated your profile");
  assert.equal(activityLabel("TaskCreated"), "Task created");
  assert.equal(
    activityLabel("TaskAssignmentAccepted"),
    "Task assignment accepted",
  );
});

test("relative time buckets, then a date after a week", () => {
  const now = new Date("2026-09-26T12:00:00Z");
  const ago = (ms: number) => new Date(now.getTime() - ms).toISOString();
  assert.equal(relativeTime(ago(10_000), now), "just now");
  assert.equal(relativeTime(ago(5 * 60_000), now), "5 min ago");
  assert.equal(relativeTime(ago(3 * 3_600_000), now), "3 h ago");
  assert.equal(relativeTime(ago(2 * 86_400_000), now), "2 d ago");
  assert.match(relativeTime(ago(30 * 86_400_000), now), /2026/);
  assert.equal(relativeTime("not a date", now), "not a date");
});
