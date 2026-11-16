/** Cache tags of the public site data the panel can change; see app/auth/revalidate/route.ts. */
export const SITE_TAGS = {
  theme: "site-theme",
  announcement: "site-announcement",
  faqs: "site-faqs",
  customFonts: "site-custom-fonts",
} as const;

export type SiteTag = (typeof SITE_TAGS)[keyof typeof SITE_TAGS];

export const SITE_TAG_LIST: readonly string[] = Object.values(SITE_TAGS);
