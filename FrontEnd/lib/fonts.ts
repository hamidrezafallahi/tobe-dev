import {
  Amiri,
  Aref_Ruqaa,
  Cairo,
  Changa,
  El_Messiri,
  Harmattan,
  Lalezar,
  Lateef,
  Lemonada,
  Mada,
  Markazi_Text,
  Noto_Naskh_Arabic,
  Noto_Nastaliq_Urdu,
  Noto_Sans_Arabic,
  Rakkas,
  Readex_Pro,
  Reem_Kufi,
  Scheherazade_New,
  Tajawal,
} from "next/font/google";

// next/font needs literal options at every call, so they are repeated instead of spread from a shared object.
// Selectable fonts of the theme studio (see lib/fontCatalog.ts). Vazirmatn and Literata stay in app/layout.tsx.
// next/font self-hosts them under /_next/static/media. preload: false means the browser downloads a font file only
// when the active theme (or the studio's preview) actually renders text in it.
const notoSansArabic = Noto_Sans_Arabic({ subsets: ["arabic", "latin"], display: "swap", preload: false, variable: "--font-noto-sans-arabic" });
const harmattan = Harmattan({ subsets: ["arabic", "latin"], display: "swap", preload: false, weight: ["400", "700"], variable: "--font-harmattan" });
const mada = Mada({ subsets: ["arabic", "latin"], display: "swap", preload: false, variable: "--font-mada" });
const tajawal = Tajawal({ subsets: ["arabic", "latin"], display: "swap", preload: false, weight: ["400", "700"], variable: "--font-tajawal" });
const cairo = Cairo({ subsets: ["arabic", "latin"], display: "swap", preload: false, variable: "--font-cairo" });
const readexPro = Readex_Pro({ subsets: ["arabic", "latin"], display: "swap", preload: false, variable: "--font-readex-pro" });
const notoNaskhArabic = Noto_Naskh_Arabic({ subsets: ["arabic", "latin"], display: "swap", preload: false, variable: "--font-noto-naskh-arabic" });
const amiri = Amiri({ subsets: ["arabic", "latin"], display: "swap", preload: false, weight: ["400", "700"], variable: "--font-amiri" });
const scheherazadeNew = Scheherazade_New({ subsets: ["arabic", "latin"], display: "swap", preload: false, weight: ["400", "700"], variable: "--font-scheherazade-new" });
const lateef = Lateef({ subsets: ["arabic", "latin"], display: "swap", preload: false, weight: ["400", "700"], variable: "--font-lateef" });
const markaziText = Markazi_Text({ subsets: ["arabic", "latin"], display: "swap", preload: false, variable: "--font-markazi" });
const lalezar = Lalezar({ subsets: ["arabic", "latin"], display: "swap", preload: false, weight: "400", variable: "--font-lalezar" });
const reemKufi = Reem_Kufi({ subsets: ["arabic", "latin"], display: "swap", preload: false, variable: "--font-reem-kufi" });
const elMessiri = El_Messiri({ subsets: ["arabic", "latin"], display: "swap", preload: false, variable: "--font-el-messiri" });
const changa = Changa({ subsets: ["arabic", "latin"], display: "swap", preload: false, variable: "--font-changa" });
const arefRuqaa = Aref_Ruqaa({ subsets: ["arabic", "latin"], display: "swap", preload: false, weight: ["400", "700"], variable: "--font-aref-ruqaa" });
const rakkas = Rakkas({ subsets: ["arabic", "latin"], display: "swap", preload: false, weight: "400", variable: "--font-rakkas" });
const lemonada = Lemonada({ subsets: ["arabic", "latin"], display: "swap", preload: false, variable: "--font-lemonada" });
const notoNastaliqUrdu = Noto_Nastaliq_Urdu({ subsets: ["arabic", "latin"], display: "swap", preload: false, variable: "--font-noto-nastaliq-urdu" });

/** Class names that define every selectable font's CSS variable; put them on <html>. */
export const fontVariables = [
  notoSansArabic,
  harmattan,
  mada,
  tajawal,
  cairo,
  readexPro,
  notoNaskhArabic,
  amiri,
  scheherazadeNew,
  lateef,
  markaziText,
  lalezar,
  reemKufi,
  elMessiri,
  changa,
  arefRuqaa,
  rakkas,
  lemonada,
  notoNastaliqUrdu,
]
  .map((font) => font.variable)
  .join(" ");
