import type { NextConfig } from "next";

// Redeploy trigger 2026-10-24: comment only, no behaviour change.
const nextConfig: NextConfig = {
  output: "standalone",
  reactStrictMode: true,
  poweredByHeader: false,
  images: {
    remotePatterns: [
      {
        protocol: "http",
        hostname: "localhost",
        pathname: "/uploads/**",
      },
    ],
  },
  async rewrites() {
    const apiOrigin = (
      process.env.INTERNAL_SERVER_SIDE_API_URL?.trim() ||
      "http://backend:8080"
    ).replace(/\/+$/, "");

    return [
      {
        source: "/uploads/:path*",
        destination: `${apiOrigin}/uploads/:path*`,
      },
      // Local :3000 must reach SignalR the same way nginx :8088 does
      {
        source: "/hubs/:path*",
        destination: `${apiOrigin}/hubs/:path*`,
      },
    ];
  },
};

export default nextConfig;
