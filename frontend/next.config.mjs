/** @type {import('next').NextConfig} */
const nextConfig = {
  // D-038: produces a self-contained server (node_modules pruned to only what's traced as used) so the
  // production image doesn't have to copy the full node_modules tree. docker/Dockerfile's final stage
  // depends on this output shape (.next/standalone + .next/static).
  output: "standalone",
  experimental: { typedRoutes: false },
  images: {
    // ASquareTextLogo uses quality={100}; Next 16 requires every used quality to be listed.
    qualities: [75, 100],
  },
  async redirects() {
    // Redirect at the routing layer (not via redirect() in app/page.tsx) so
    // "/" never renders before redirecting. Rendering-then-redirecting on the
    // root route triggers a Turbopack/dev-overlay bug where the "Home"
    // component's render-timing mark is measured against the new
    // navigation's performance timeline, throwing:
    // "Failed to execute 'measure' on 'Performance': 'Home' cannot have a
    // negative time stamp." Keep this path in sync with PAGE_HREFS.dashboard
    // in src/shared/config/sidebar.config.ts.
    return [
      {
        source: "/",
        destination: "/overview/dashboard",
        permanent: false,
      },
    ];
  },
};
export default nextConfig;
