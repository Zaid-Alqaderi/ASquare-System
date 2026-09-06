/** @type {import('next').NextConfig} */
const nextConfig = {
  experimental: { typedRoutes: false },
  async redirects() {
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

