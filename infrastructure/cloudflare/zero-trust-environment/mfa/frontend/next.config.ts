import type { NextConfig } from "next";
import path from "node:path";
import { fileURLToPath } from "node:url";

// `.dev.vars` is the Wrangler-style local env file. It is loaded here instead of with `node --env-file`: Next forwards
// node's flags to its dev workers through NODE_OPTIONS, and Node rejects --env-file there ("is not allowed in
// NODE_OPTIONS"), so `npm run dev` exited immediately. Values already in the environment win, as with --env-file.
try {
  process.loadEnvFile(path.join(path.dirname(fileURLToPath(import.meta.url)), ".dev.vars"));
} catch {
  // No .dev.vars: the defaults below apply.
}

// Browser-facing worker origin (CORS Allow-Origin when the worker loads Next assets).
const workerOrigin = (
  process.env.NEXT_PUBLIC_MFA_API_URL?.trim() || "http://localhost:8788"
).replace(/\/$/, "");

// Server-side rewrite target. Defaults to the browser origin; Docker Compose sets
// MFA_API_REWRITE_URL=http://mfa-worker:8788 so the Next container can reach the worker.
const rewriteWorkerOrigin = (
  process.env.MFA_API_REWRITE_URL?.trim() || workerOrigin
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
        destination: `${rewriteWorkerOrigin}/api/:path*`,
      },
    ];
  },
};

export default nextConfig;
