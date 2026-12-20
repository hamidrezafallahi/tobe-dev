import PublicAnalytics from "@components/site/PublicAnalytics";
import type { Metadata, Viewport } from "next";
import { Literata, Vazirmatn } from "next/font/google";

import PwaProvider from "@components/pwa/PwaProvider";
import ScrollToTop from "@components/shell/ScrollToTop";
import { SiteChromeProvider } from "@components/site/SiteChrome";
import ReduxProvider from "@store/provider";
import { siteBaseUrl, siteName } from "@lib/api";
import { localeDir } from "@lib/i18n/locale";
import { getI18n, getLocale } from "@lib/i18n/server";
import { fontVariables } from "@lib/fonts";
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

export async function generateMetadata(): Promise<Metadata> {
  // Titles follow the visitor's language; the description and Open Graph data stay Persian, since search engines
  // and link previews request the page without the language cookie.
  const { t, locale } = await getI18n();
  const brand = locale === "fa" ? siteName : t("brand.siteName");
  return {
    metadataBase: new URL(siteBaseUrl),
    title: {
      default: `${brand} — ${t("brand.tagline")}`,
      template: `%s | ${brand}`,
    },
    description:
      "کلاس زبان آنلاین و زنده در گروه‌های حداکثر ۱۰ نفره، با تعیین سطح رایگان، درس‌های گرامر، کتابخانهٔ چندرسانه‌ای و گواهی قابل استعلام.",
    openGraph: { type: "website", locale: "fa_IR", siteName },
    verification: {
      ...(process.env.GOOGLE_SITE_VERIFICATION?.trim()
        ? { google: process.env.GOOGLE_SITE_VERIFICATION.trim() }
        : {}),
      ...(process.env.BING_SITE_VERIFICATION?.trim()
        ? { other: { "msvalidate.01": process.env.BING_SITE_VERIFICATION.trim() } }
        : {}),
    },
    applicationName: siteName,
    appleWebApp: { capable: true, title: "tobe", statusBarStyle: "default" },
    icons: { apple: "/icons/apple-touch-icon.png" },
  };
}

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
  // The strip above the public header comes from the announcement bar the panel scheduled (a cached fetch).
  // Colours are not rendered here: /theme.css (app/theme.css/route.ts) serves the active ThemeSetting.
  const announcement = await getCurrentAnnouncement();
  // Persian unless the visitor picked English (li_locale cookie). Reading the cookie renders pages per request, so
  // the HTML is never cached across visitors with different languages; crawlers send no cookie and get Persian.
  const locale = await getLocale();

  return (
    <html lang={locale} dir={localeDir(locale)} className={`${vazirmatn.variable} ${literata.variable} ${fontVariables}`}>
      <head>
        <link id="site-theme" rel="stylesheet" href="/theme.css" />
      </head>
      <body className={`${vazirmatn.variable} ${literata.variable}`}>
        <ReduxProvider locale={locale}>
          <PwaProvider />
          <SiteChromeProvider announcement={announcement}>{children}</SiteChromeProvider>
          <ScrollToTop />
          <PublicAnalytics enabled={process.env.PUBLIC_ANALYTICS_ENABLED === "true"} />
        </ReduxProvider>
      </body>
    </html>
  );
}
