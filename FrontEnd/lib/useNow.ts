"use client";

import { useSyncExternalStore } from "react";

/**
 * Current time rounded down to `stepMs`, refreshed every step. 0 during server render and hydration, so
 * time-dependent text never causes a hydration mismatch (callers treat 0 as "not known yet").
 */
export function useNow(stepMs = 60_000): number {
  return useSyncExternalStore(
    (onChange) => {
      const id = window.setInterval(onChange, stepMs);
      return () => window.clearInterval(id);
    },
    () => Math.floor(Date.now() / stepMs) * stepMs,
    () => 0
  );
}

const noop = () => () => undefined;

/** True once the page has hydrated in the browser. */
export function useHydrated(): boolean {
  return useSyncExternalStore(
    noop,
    () => true,
    () => false
  );
}
