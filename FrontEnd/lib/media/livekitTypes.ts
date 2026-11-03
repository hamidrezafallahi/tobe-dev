/** The livekit-client module, loaded on demand so the legacy provider never downloads it. */
export type LiveKitModule = typeof import("livekit-client");

let loading: Promise<LiveKitModule> | null = null;

export function loadLiveKit(): Promise<LiveKitModule> {
  loading ??= import("livekit-client").then(
    (lk) => {
      lk.setLogLevel("warn");
      return lk;
    },
    (err: unknown) => {
      // A failed chunk download (flaky network) must not stick: the next call tries again.
      loading = null;
      throw err;
    }
  );
  return loading;
}
