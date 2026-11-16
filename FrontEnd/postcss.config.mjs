import { fileURLToPath } from "node:url";

const config = {
  // font-scale runs after Tailwind so it also sees the utilities and the inlined @imports (see postcss/font-scale.cjs).
  // An absolute path: Turbopack resolves plugin names from its own build folder, not from this file.
  plugins: ["@tailwindcss/postcss", fileURLToPath(new URL("./postcss/font-scale.cjs", import.meta.url))],
};

export default config;
