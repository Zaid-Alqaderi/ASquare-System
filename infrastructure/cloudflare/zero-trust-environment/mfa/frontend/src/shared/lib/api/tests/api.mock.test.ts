import assert from "node:assert/strict";
import { describe, it } from "node:test";
import {
  MOCK_CHALLENGE_ID,
  MOCK_RECOVERY_CODE,
  MOCK_RECOVERY_CODES,
  MOCK_SHARED_SECRET,
  MOCK_TOTP_CODE,
  mockBeginEnrollment,
  mockCompleteChallenge,
  mockConfirmEnrollment,
} from "../mock/mfa.mock";

describe("mockBeginEnrollment", () => {
  it("returns READY for a non-empty proof", async () => {
    const response = await mockBeginEnrollment({ proof: "preview" });

    assert.equal(response.result, "READY");
    if (response.result === "READY") {
      assert.equal(response.sharedSecret, MOCK_SHARED_SECRET);
      assert.equal(response.challengeId, MOCK_CHALLENGE_ID);
    }
  });

  it("returns INVALID_PROOF for an empty proof", async () => {
    const response = await mockBeginEnrollment({ proof: "   " });

    assert.equal(response.result, "INVALID_PROOF");
  });
});

describe("mockConfirmEnrollment", () => {
  it("returns eight recovery codes for the happy-path TOTP", async () => {
    const response = await mockConfirmEnrollment({
      proof: "preview",
      challengeId: MOCK_CHALLENGE_ID,
      code: MOCK_TOTP_CODE,
    });

    assert.deepEqual(response, {
      result: "CONFIRMED",
      recoveryCodes: [...MOCK_RECOVERY_CODES],
    });
  });

  it("returns INVALID_CODE for a wrong TOTP", async () => {
    const response = await mockConfirmEnrollment({
      proof: "preview",
      challengeId: MOCK_CHALLENGE_ID,
      code: "000000",
    });

    assert.equal(response.result, "INVALID_CODE");
  });
});

describe("mockCompleteChallenge", () => {
  it("accepts the happy-path TOTP", async () => {
    const response = await mockCompleteChallenge({
      proof: "preview",
      code: MOCK_TOTP_CODE,
    });

    assert.equal(response.result, "SIGNED_IN");
  });

  it("accepts the happy-path recovery code", async () => {
    const response = await mockCompleteChallenge({
      proof: "preview",
      code: MOCK_RECOVERY_CODE.toLowerCase(),
    });

    assert.equal(response.result, "SIGNED_IN");
  });

  it("rejects an unknown code", async () => {
    const response = await mockCompleteChallenge({
      proof: "preview",
      code: "999999",
    });

    assert.equal(response.result, "INVALID_CODE");
  });
});
