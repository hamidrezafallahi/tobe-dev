import type { Metadata, Viewport } from "next";
import { Literata, Vazirmatn } from "next/font/google";

import ReduxProvider from "@store/provider";
import { siteBaseUrl, siteName } from "@lib/api";

import "./globals.css";

const vazirmatn = Vazirmatn({
  subsets: ["arabic", "latin"],
  variable: "--font-vazirmatn",
  display: "swap",
});

const literata = Literata({
  subsets: ["latin"],
  style: ["normal", "italic"],
  variable: "--font-literata",
  display: "swap",
});

export const metadata: Metadata = {
  metadataBase: new URL(siteBaseUrl),
  title: {
    default: `${siteName} — کلاس زبان آنلاین در گروه‌های کوچک`,
    template: `%s | ${siteName}`,
  },
  description:
    "کلاس زبان آنلاین و زنده در گروه‌های حداکثر ۱۰ نفره، با تعیین سطح رایگان، درس‌های گرامر، کتابخانهٔ چندرسانه‌ای و گواهی قابل استعلام.",
  openGraph: { type: "website", locale: "fa_IR", siteName },
};

export const viewport: Viewport = {
  width: "device-width",
  initialScale: 1,
  maximumScale: 5,
  viewportFit: "cover",
  themeColor: "#0B2340",
};

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="fa" dir="rtl">
      <body className={`${vazirmatn.variable} ${literata.variable}`}>
        <ReduxProvider>{children}</ReduxProvider>
      </body>
    </html>
  );
}
