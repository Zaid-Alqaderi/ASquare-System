import { SELF } from "cloudflare:test";
import { describe, expect, it } from "vitest";

describe("machine identity worker", () => {
	it("responds to /health", async () => {
		const response = await SELF.fetch("https://example.com/health");

		expect(response.status).toBe(200);
		expect(await response.json()).toEqual({ status: "healthy" });
	});
});
