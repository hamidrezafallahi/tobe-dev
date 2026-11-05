import type { MessageKey } from "@lib/i18n/messages";

const phone = process.env.NEXT_PUBLIC_INSTITUTE_PHONE?.trim() ?? "";
/** Empty until set; unlike contactDetails it never falls back to the placeholder text. */
export const instituteAddress = process.env.NEXT_PUBLIC_INSTITUTE_ADDRESS?.trim() ?? "";
const email = process.env.NEXT_PUBLIC_INSTITUTE_EMAIL?.trim() ?? "";

/** Institute contact details (set NEXT_PUBLIC_INSTITUTE_* env vars; a placeholder in the page's language until supplied). */
export function contactDetails(t: (key: MessageKey) => string) {
  return {
    phone: phone || t("contactInfo.phone"),
    address: instituteAddress || t("contactInfo.address"),
    email: email || t("contactInfo.email"),
  };
}

/** Social pages; a network without an address is not shown (no placeholder links). Labels: social.<key>. */
export const socialLinks: Array<{ key: "telegram" | "instagram" | "linkedin"; href: string }> = [
  { key: "telegram" as const, href: process.env.NEXT_PUBLIC_INSTITUTE_TELEGRAM?.trim() ?? "" },
  { key: "instagram" as const, href: process.env.NEXT_PUBLIC_INSTITUTE_INSTAGRAM?.trim() ?? "" },
  { key: "linkedin" as const, href: process.env.NEXT_PUBLIC_INSTITUTE_LINKEDIN?.trim() ?? "" },
].filter((s) => /^https:\/\//i.test(s.href));
