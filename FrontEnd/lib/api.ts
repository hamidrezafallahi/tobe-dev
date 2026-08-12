const DEFAULT_INTERNAL_API_ORIGIN = "http://backend:8080";

function trimTrailingSlash(value: string) {
  return value.replace(/\/+$/, "");
}

function ensureApiSuffix(value: string) {
  const normalized = trimTrailingSlash(value);
  if (!normalized) return "";
  return normalized.endsWith("/api") ? normalized : `${normalized}/api`;
}

/** Browser calls go through Next BFF so httpOnly cookies attach as Authorization. */
export const browserApiBaseUrl = "/auth/bff";
export const browserAuthBaseUrl = "/auth";

const internalServerOrigin =
  process.env.INTERNAL_SERVER_SIDE_API_URL?.trim() ||
  process.env.NEXT_PUBLIC_INTERNAL_API_URL?.trim() ||
  DEFAULT_INTERNAL_API_ORIGIN;

export const serverApiBaseUrl = ensureApiSuffix(internalServerOrigin);

export const serverOrigin = trimTrailingSlash(internalServerOrigin);

export const siteBaseUrl = trimTrailingSlash(
  process.env.NEXT_PUBLIC_SITE_URL?.trim() || "http://localhost"
);

export const siteName =
  process.env.NEXT_PUBLIC_SITE_NAME?.trim() || "Language Institute";
