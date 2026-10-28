/** Institute contact details (set NEXT_PUBLIC_INSTITUTE_* env vars; placeholders until supplied). */
export const contactPhone = process.env.NEXT_PUBLIC_INSTITUTE_PHONE?.trim() || "[شمارهٔ تماس پذیرش]";
export const contactAddress = process.env.NEXT_PUBLIC_INSTITUTE_ADDRESS?.trim() || "[نشانی مؤسسه]";
export const contactEmail = process.env.NEXT_PUBLIC_INSTITUTE_EMAIL?.trim() || "[ایمیل پشتیبانی]";

/** Social pages; a network without an address is not shown (no placeholder links). */
export const socialLinks: Array<{ key: "telegram" | "instagram" | "linkedin"; label: string; href: string }> = [
  { key: "telegram" as const, label: "تلگرام", href: process.env.NEXT_PUBLIC_INSTITUTE_TELEGRAM?.trim() ?? "" },
  { key: "instagram" as const, label: "اینستاگرام", href: process.env.NEXT_PUBLIC_INSTITUTE_INSTAGRAM?.trim() ?? "" },
  { key: "linkedin" as const, label: "لینکدین", href: process.env.NEXT_PUBLIC_INSTITUTE_LINKEDIN?.trim() ?? "" },
].filter((s) => /^https:\/\//i.test(s.href));
