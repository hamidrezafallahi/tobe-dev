import type { Metadata, Viewport } from "next";
import { Literata, Vazirmatn } from "next/font/google";

import { SiteChromeProvider } from "@components/site/SiteChrome";
import ReduxProvider from "@store/provider";
import { siteBaseUrl, siteName } from "@lib/api";
import { getCurrentAnnouncement } from "@lib/siteSettings";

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

export default async function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  // The strip above the public header comes from the announcement bar the panel scheduled; a cached fetch, so
  // static pages stay static (ISR). Colours are not rendered here: /theme.css (app/theme.css/route.ts) serves the
  // active ThemeSetting, so a static page never shows the palette it was built with.
  const announcement = await getCurrentAnnouncement();

  return (
    <html lang="fa" dir="rtl">
      <head>
        <link id="site-theme" rel="stylesheet" href="/theme.css" />
      </head>
      <body className={`${vazirmatn.variable} ${literata.variable}`}>
        <ReduxProvider>
          <SiteChromeProvider announcement={announcement}>{children}</SiteChromeProvider>
        </ReduxProvider>
      </body>
    </html>
  );
}
