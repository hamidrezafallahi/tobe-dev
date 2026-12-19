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
  async headers() {
    return [
      {
        source: "/sw.js",
        headers: [
          { key: "Content-Type", value: "application/javascript; charset=utf-8" },
          { key: "Cache-Control", value: "no-cache, no-store, must-revalidate" },
          { key: "Content-Security-Policy", value: "default-src 'self'; script-src 'self'" },
        ],
      },
      {
        source: "/offline.html",
        headers: [{ key: "Cache-Control", value: "no-cache" }],
      },
    ];
  },
  async rewrites() {
    const apiOrigin = (
      process.env.INTERNAL_SERVER_SIDE_API_URL?.trim() ||
      "http://backend:8080"
    ).replace(/\/+$/, "");

    return [
      {
        source: "/:key([A-Za-z0-9-]{8,128}).txt",
        destination: "/indexnow-key/:key",
      },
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
