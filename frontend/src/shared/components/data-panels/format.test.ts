import assert from "node:assert/strict";
import test from "node:test";
import { isIanaTimeZoneId, localTimeZoneId } from "./format";

test("time zone helpers emit and accept backend-compatible IANA identifiers", () => {
  assert.equal(isIanaTimeZoneId("Asia/Amman"), true);
  assert.equal(isIanaTimeZoneId("Etc/UTC"), true);
  assert.equal(isIanaTimeZoneId("UTC"), false);
  assert.equal(isIanaTimeZoneId("Jordan Standard Time"), false);
  assert.equal(isIanaTimeZoneId("Not/AZone"), false);
  assert.equal(isIanaTimeZoneId(localTimeZoneId()), true);
});
