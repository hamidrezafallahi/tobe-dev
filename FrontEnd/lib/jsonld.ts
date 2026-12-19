import { siteBaseUrl, siteName } from "@lib/api";

export const orgId = `${siteBaseUrl}/#org`;
export const siteId = `${siteBaseUrl}/#site`;

export function absoluteUrl(pathOrUrl?: string | null) {
  if (!pathOrUrl) return undefined;
  if (/^https?:\/\//i.test(pathOrUrl)) return pathOrUrl;
  return `${siteBaseUrl}${pathOrUrl.startsWith("/") ? pathOrUrl : `/${pathOrUrl}`}`;
}

export function organizationLd() {
  return {
    "@type": "EducationalOrganization",
    "@id": orgId,
    name: siteName,
    url: siteBaseUrl,
  };
}

/** Schema.org Offer uses ISO currency. TOBE stores IRR; IRT (toman) is converted once: 1 toman = 10 rial. */
export function offerLd(amount?: number | null, currency?: string | null, url?: string, availability?: string) {
  if (amount == null || !Number.isFinite(amount) || amount < 0) return undefined;
  const raw = (currency || "IRR").toUpperCase();
  const price = raw === "IRT" || raw === "TOMAN" ? amount * 10 : amount;
  const priceCurrency = raw === "IRT" || raw === "TOMAN" ? "IRR" : raw;
  return {
    "@type": "Offer",
    price,
    priceCurrency,
    url: url ?? siteBaseUrl,
    ...(availability ? { availability } : {}),
  };
}

export function breadcrumbLd(items: Array<{ name: string; path: string }>) {
  return {
    "@type": "BreadcrumbList",
    itemListElement: items.map((item, index) => ({
      "@type": "ListItem",
      position: index + 1,
      name: item.name,
      item: item.path === "/" ? siteBaseUrl : `${siteBaseUrl}${item.path}`,
    })),
  };
}
