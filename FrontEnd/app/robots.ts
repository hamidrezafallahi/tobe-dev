import type { MetadataRoute } from "next";

import { siteBaseUrl } from "@lib/api";

const privatePaths = ["/dashboard", "/account", "/auth", "/login", "/register", "/classroom", "/classroom-tools-preview", "/join", "/api/", "/verify"];
const searchCrawlers = ["Googlebot", "Bingbot", "OAI-SearchBot", "ChatGPT-User", "PerplexityBot", "Claude-SearchBot", "Applebot", "DuckDuckBot"];
const trainingCrawlers = ["GPTBot", "Google-Extended", "ClaudeBot", "anthropic-ai", "CCBot", "Bytespider"];

/** Public pages are open to crawlers; the panel, sign-in flows, the classroom and the API are not. */
export default function robots(): MetadataRoute.Robots {
  return {
    rules: [
      {
        userAgent: "*",
        allow: "/",
        disallow: privatePaths,
      },
      ...searchCrawlers.map(userAgent => ({ userAgent, allow: "/", disallow: privatePaths })),
      ...trainingCrawlers.map(userAgent => ({ userAgent, disallow: "/" })),
    ],
    sitemap: `${siteBaseUrl}/sitemap.xml`,
    host: siteBaseUrl,
  };
}
