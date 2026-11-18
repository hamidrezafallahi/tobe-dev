/*
 * Only the API may command the bot. Every request carries a timestamp and an HMAC-SHA256 over
 * "<timestamp>.<METHOD>.<path>.<body>", keyed with the LiveKit API secret the API and the bot both already have.
 * Same scheme as the API's MediaBotClient.
 */
import { createHmac, timingSafeEqual } from "node:crypto";

export const MAX_SKEW_SECONDS = 120;

export function sign(secret, timestamp, method, pathname, body) {
  return createHmac("sha256", secret).update(`${timestamp}.${method.toUpperCase()}.${pathname}.${body}`).digest("hex");
}

/** True when the signature matches and the timestamp is recent. */
export function verify(secret, { timestamp, signature, method, pathname, body, nowSeconds = Math.floor(Date.now() / 1000) }) {
  if (!secret || typeof timestamp !== "string" || typeof signature !== "string") return false;
  const ts = Number(timestamp);
  if (!Number.isInteger(ts) || Math.abs(nowSeconds - ts) > MAX_SKEW_SECONDS) return false;
  const expected = Buffer.from(sign(secret, timestamp, method, pathname, body), "hex");
  const given = Buffer.from(signature, "hex");
  return given.length === expected.length && timingSafeEqual(given, expected);
}
