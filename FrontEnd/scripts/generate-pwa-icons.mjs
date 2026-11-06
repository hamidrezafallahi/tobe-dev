// Builds public/icons/* from public/logo.webp. Run from FrontEnd after the logo changes: node scripts/generate-pwa-icons.mjs
// The round text of the logo is unreadable at icon size, so only the emblem inside it is used.
import { mkdir } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";

import sharp from "sharp";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const out = path.join(root, "public", "icons");

// Where the emblem sits in the 1024px logo: the globe, and the figure's head that sticks out of it.
const CROP = { left: 93, top: 108, width: 820, height: 820 };
const GLOBE = { x: 515, y: 522, r: 392 };
const HEAD = { x: 293, y: 260, r: 80 };

const emblemMask = () => {
  const dot = ({ x, y, r }) => `<circle cx="${x - CROP.left}" cy="${y - CROP.top}" r="${r}" fill="#fff"/>`;
  return Buffer.from(`<svg width="${CROP.width}" height="${CROP.height}">${dot(GLOBE)}${dot(HEAD)}</svg>`);
};

async function emblem(size) {
  const cropped = await sharp(path.join(root, "public", "logo.webp"))
    .flatten({ background: "#ffffff" })
    .extract(CROP)
    .composite([{ input: emblemMask(), blend: "dest-in" }])
    .png()
    .toBuffer();
  return sharp(cropped).resize(size, size, { kernel: "lanczos3" }).png().toBuffer();
}

/** The emblem on a white square; `share` is how much of the side it fills. */
async function onWhite(size, share, cornerRadius = 0) {
  const inner = Math.round(size * share);
  const edge = Math.round((size - inner) / 2);
  const tile = await sharp({ create: { width: size, height: size, channels: 4, background: "#ffffff" } })
    .composite([{ input: await emblem(inner), left: edge, top: edge }])
    .png()
    .toBuffer();
  if (!cornerRadius) return sharp(tile).flatten({ background: "#ffffff" }).png();
  const mask = Buffer.from(`<svg width="${size}" height="${size}"><rect width="${size}" height="${size}" rx="${cornerRadius}" fill="#fff"/></svg>`);
  return sharp(tile).composite([{ input: mask, blend: "dest-in" }]).png();
}

/** Android draws the status-bar badge from the alpha channel alone: white shape, transparent background. */
async function badge(size) {
  const inner = Math.round(size * 0.92);
  const edge = Math.round((size - inner) / 2);
  const shape = await sharp({ create: { width: size, height: size, channels: 3, background: "#ffffff" } })
    .composite([{ input: await emblem(inner), left: edge, top: edge }])
    .flatten({ background: "#ffffff" })
    .greyscale()
    .negate()
    .linear(1.8, 0)
    .raw()
    .toBuffer({ resolveWithObject: true });
  const { data, info } = shape;
  const pixels = Buffer.alloc(info.width * info.height * 4);
  for (let i = 0; i < info.width * info.height; i += 1) {
    pixels.fill(255, i * 4, i * 4 + 3);
    pixels[i * 4 + 3] = data[i * info.channels];
  }
  return sharp(pixels, { raw: { width: info.width, height: info.height, channels: 4 } }).png();
}

await mkdir(out, { recursive: true });
await (await onWhite(192, 0.88, 38)).toFile(path.join(out, "icon-192.png"));
await (await onWhite(512, 0.88, 100)).toFile(path.join(out, "icon-512.png"));
await (await onWhite(192, 0.7)).toFile(path.join(out, "icon-maskable-192.png"));
await (await onWhite(512, 0.7)).toFile(path.join(out, "icon-maskable-512.png"));
await (await onWhite(180, 0.84)).toFile(path.join(out, "apple-touch-icon.png"));
await (await badge(96)).toFile(path.join(out, "badge-96.png"));
