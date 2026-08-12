import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  output: "standalone",
  reactStrictMode: true,
  poweredByHeader: false,
  eslint: {
    ignoreDuringBuilds: true,
  },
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
    const uploadsOrigin = (
      process.env.INTERNAL_SERVER_SIDE_API_URL?.trim() ||
      "http://backend:8080"
    ).replace(/\/+$/, "");

    return [
      {
        source: "/uploads/:path*",
        destination: `${uploadsOrigin}/uploads/:path*`,
      },
    ];
  },
};

export default nextConfig;
