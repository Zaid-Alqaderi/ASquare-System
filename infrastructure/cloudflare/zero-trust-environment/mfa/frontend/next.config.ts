import type { NextConfig } from "next";
import path from "node:path";
import { fileURLToPath } from "node:url";

const workerOrigin = (
  process.env.NEXT_PUBLIC_MFA_API_URL?.trim() || "http://localhost:8788"
).replace(/\/$/, "");

const frontendOrigin = (
  process.env.MFA_FRONTEND_ORIGIN?.trim() || "http://localhost:3001"
).replace(/\/$/, "");

const nextConfig: NextConfig = {
  agentRules: false,
  ...(process.env.NODE_ENV !== "production"
    ? {
        // Challenge is opened on the Worker (:8788) while Next remains on :3001.
        // Absolute asset URLs keep enrollment on :3001 working; CORS below lets
        // the Worker origin load next/font files from that prefix.
        assetPrefix: frontendOrigin,
        allowedDevOrigins: ["localhost", "127.0.0.1"],
      }
    : {}),
  async headers() {
    if (process.env.NODE_ENV === "production") {
      return [];
    }

    return [
      {
        source: "/_next/static/:path*",
        headers: [
          {
            key: "Access-Control-Allow-Origin",
            value: workerOrigin,
          },
          {
            key: "Access-Control-Allow-Methods",
            value: "GET, HEAD, OPTIONS",
          },
          {
            key: "Vary",
            value: "Origin",
          },
        ],
      },
    ];
  },
  turbopack: {
    root: path.dirname(fileURLToPath(import.meta.url)),
  },
  async rewrites() {
    if (process.env.NODE_ENV === "production") {
      return [];
    }

    return [
      {
        source: "/api/:path*",
        destination: `${workerOrigin}/api/:path*`,
      },
    ];
  },
};

export default nextConfig;
