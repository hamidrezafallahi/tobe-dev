const isProd = process.env.NODE_ENV === "production";

export const ACCESS_COOKIE = "instituteAccess";
export const REFRESH_COOKIE = "instituteRefresh";
/** Non-httpOnly flag for client UI only — never stores a token. */
export const SESSION_FLAG_COOKIE = "instituteSession";

export const accessCookieOptions = {
  httpOnly: true,
  secure: isProd,
  sameSite: "lax" as const,
  path: "/",
  maxAge: 60 * 60,
};

// Matches the API's refresh-token lifetime (14 days), so the cookie never outlives the token it carries.
export const refreshCookieOptions = {
  httpOnly: true,
  secure: isProd,
  sameSite: "lax" as const,
  path: "/",
  maxAge: 60 * 60 * 24 * 14,
};

export const sessionFlagCookieOptions = {
  httpOnly: false,
  secure: isProd,
  sameSite: "lax" as const,
  path: "/",
  maxAge: 60 * 60 * 24 * 14,
};
