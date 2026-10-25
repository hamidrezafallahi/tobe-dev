import type { Metadata, Viewport } from "next";
import { Literata, Vazirmatn } from "next/font/google";

import { SiteChromeProvider } from "@components/site/SiteChrome";
import ReduxProvider from "@store/provider";
import { siteBaseUrl, siteName } from "@lib/api";
import { getActiveTheme, getCurrentAnnouncement } from "@lib/siteSettings";
import { themeToCss } from "@lib/theme";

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
  // Colours come from the active ThemeSetting and the strip above the public header from the announcement bar
  // the panel scheduled; both are cached fetches, so static pages stay static (ISR).
  const [theme, announcement] = await Promise.all([getActiveTheme(), getCurrentAnnouncement()]);
  const themeCss = themeToCss(theme);

  return (
    <html lang="fa" dir="rtl">
      <head>{themeCss ? <style id="site-theme" dangerouslySetInnerHTML={{ __html: themeCss }} /> : null}</head>
      <body className={`${vazirmatn.variable} ${literata.variable}`}>
        <ReduxProvider>
          <SiteChromeProvider announcement={announcement}>{children}</SiteChromeProvider>
        </ReduxProvider>
      </body>
    </html>
  );
}
