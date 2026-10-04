import type { NextConfig } from "next";
import path from "node:path";
import { fileURLToPath } from "node:url";

const nextConfig: NextConfig = {
  turbopack: {
    root: path.dirname(fileURLToPath(import.meta.url)),
  },

  async rewrites() {
    if (process.env.NODE_ENV === "production") {
      return [];
    }

    // Server-side only. Browser clients keep NEXT_PUBLIC_HUMAN_IDENTITY_API_URL (localhost).
    // In Docker Compose set HUMAN_IDENTITY_API_REWRITE_URL=http://identity-worker:8787.
    const rewriteOrigin = (
      process.env.HUMAN_IDENTITY_API_REWRITE_URL?.trim() || "http://localhost:8787"
    ).replace(/\/$/, "");

    return [
      {
        source: "/api/:path*",
        destination: `${rewriteOrigin}/api/:path*`,
      },
    ];
  },
};

export default nextConfig;
