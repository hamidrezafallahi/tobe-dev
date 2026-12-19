import type { MetadataRoute } from "next";

import { siteBaseUrl } from "@lib/api";

/** Public pages are open to crawlers; the panel, sign-in flows, the classroom and the API are not. */
export default function robots(): MetadataRoute.Robots {
  return {
    rules: [
      {
        userAgent: "*",
        allow: "/",
        disallow: ["/dashboard", "/account", "/auth", "/login", "/register", "/classroom", "/classroom-tools-preview", "/join", "/api/", "/verify"],
      },
    ],
    sitemap: `${siteBaseUrl}/sitemap.xml`,
    host: siteBaseUrl,
  };
}
