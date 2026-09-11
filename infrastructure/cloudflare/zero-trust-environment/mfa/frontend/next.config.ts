import type { NextConfig } from "next";
import path from "node:path";
import { fileURLToPath } from "node:url";

const workerOrigin = (
  process.env.NEXT_PUBLIC_MFA_API_URL?.trim() || "http://localhost:8788"
).replace(/\/$/, "");

const nextConfig: NextConfig = {
  agentRules: false,
  turbopack: {
    root: path.dirname(fileURLToPath(import.meta.url)),
  },
  async rewrites() {
    return [
      {
        source: "/enrollment/:path*",
        destination: `${workerOrigin}/enrollment/:path*`,
      },
    ];
  },
};

export default nextConfig;
