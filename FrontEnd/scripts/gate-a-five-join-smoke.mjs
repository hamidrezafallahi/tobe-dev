/**
 * Gate A — 5 concurrent hub joins (staging smoke). Wrapper for capacity smoke.
 * Run: API_URL=http://localhost:8080 node scripts/gate-a-five-join-smoke.mjs
 */
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import path from "node:path";

const dir = path.dirname(fileURLToPath(import.meta.url));
const res = spawnSync(process.execPath, ["scripts/classroom-capacity-smoke.mjs"], {
  stdio: "inherit",
  env: { ...process.env, PEER_COUNT: "5" },
  cwd: path.join(dir, ".."),
});
process.exit(res.status ?? 1);
