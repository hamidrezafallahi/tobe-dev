/** Institute contact details (set NEXT_PUBLIC_INSTITUTE_* env vars; placeholders until supplied). */
export const contactPhone = process.env.NEXT_PUBLIC_INSTITUTE_PHONE?.trim() || "[شمارهٔ تماس پذیرش]";
export const contactAddress = process.env.NEXT_PUBLIC_INSTITUTE_ADDRESS?.trim() || "[نشانی مؤسسه]";
export const contactEmail = process.env.NEXT_PUBLIC_INSTITUTE_EMAIL?.trim() || "[ایمیل پشتیبانی]";
