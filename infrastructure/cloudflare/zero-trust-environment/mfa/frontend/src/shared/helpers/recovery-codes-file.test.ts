import assert from "node:assert/strict";
import { describe, it } from "node:test";
import {
  RECOVERY_CODES_CSV_HEADER,
  buildRecoveryCodesCsv,
  escapeCsvField,
} from "./recovery-codes-file";

describe("escapeCsvField", () => {
  it("leaves alphanumeric recovery codes unchanged", () => {
    assert.equal(escapeCsvField("A1B2C3D4E5"), "A1B2C3D4E5");
  });

  it("quotes fields that contain commas, quotes, or line breaks", () => {
    assert.equal(escapeCsvField('code,with"quote'), '"code,with""quote"');
    assert.equal(escapeCsvField("line\nbreak"), '"line\nbreak"');
  });
});

describe("buildRecoveryCodesCsv", () => {
  it("builds a CSV with a header and one code per row", () => {
    const csv = buildRecoveryCodesCsv(["A1B2C3D4E5", "F6G7H8I9J0"]);

    assert.equal(
      csv,
      `${RECOVERY_CODES_CSV_HEADER}\r\nA1B2C3D4E5\r\nF6G7H8I9J0\r\n`,
    );
  });
});
