import type { NextConfig } from "next";
import path from "node:path";
import { fileURLToPath } from "node:url";

const workerOrigin = (
  process.env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL?.trim() ||
  "http://localhost:8787"
).replace(/\/$/, "");

const nextConfig: NextConfig = {
  turbopack: {
    root: path.dirname(fileURLToPath(import.meta.url)),
  },
  async rewrites() {
    return [
      {
        source: "/activation/:path*",
        destination: `${workerOrigin}/activation/:path*`,
      },
    ];
  },
};

export default nextConfig;
