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
  const raw = (currency || "IRR").trim().toUpperCase();
  if (!["IRR", "IRT", "TOMAN"].includes(raw)) return undefined;
  const price = raw === "IRT" || raw === "TOMAN" ? amount * 10 : amount;
  if (!Number.isFinite(price)) return undefined;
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


export type PublicCourseSchema = {
  id: number; name: string; code: string; description?: string | null; feeAmount?: number | null; feeCurrency?: string | null;
  openClasses: Array<{ id: number; title: string; deliveryMode?: string | null; termStartDate?: string | null; termEndDate?: string | null;
    teacherName?: string | null; durationMinutes?: number | null; feeAmount?: number | null; feeCurrency?: string | null; seatsLeft: number }>;
};

/** Values come exclusively from the public catalog DTO. Never manufacture prices, teachers or dates. */
export function courseLd(course: PublicCourseSchema) {
  const url = `${siteBaseUrl}/courses/${course.id}`;
  const instances = course.openClasses.map(c => ({
    "@type": "CourseInstance", "@id": `${url}#class-${c.id}`, name: c.title,
    courseMode: c.deliveryMode?.toLowerCase() === "online" ? "Online" : c.deliveryMode || undefined,
    ...(c.termStartDate ? { startDate: c.termStartDate } : {}), ...(c.termEndDate ? { endDate: c.termEndDate } : {}),
    ...(c.teacherName ? { instructor: { "@type": "Person", name: c.teacherName } } : {}),
    ...(offerLd(c.feeAmount, c.feeCurrency, url, c.seatsLeft > 0 ? "https://schema.org/InStock" : "https://schema.org/SoldOut") ?
      { offers: offerLd(c.feeAmount, c.feeCurrency, url, c.seatsLeft > 0 ? "https://schema.org/InStock" : "https://schema.org/SoldOut") } : {}),
  }));
  return {
    "@type": "Course", "@id": `${url}#course`, name: course.name,
    description: course.description || undefined, url, courseCode: course.code, provider: { "@id": orgId },
    ...(offerLd(course.feeAmount, course.feeCurrency, url) ? { offers: offerLd(course.feeAmount, course.feeCurrency, url) } : {}),
    ...(instances.length ? { hasCourseInstance: instances } : {}),
  };
}
