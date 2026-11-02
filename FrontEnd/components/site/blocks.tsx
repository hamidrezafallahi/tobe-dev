// Cards are client components (they follow the visitor's language); re-exported here for existing imports.
export { CourseCard, ReviewCard, TeacherCard } from "@components/site/cards";
export { CANDO, MODE_KEY, canDo } from "@components/site/levels";

/** Inline JSON-LD for SEO (rendered in server components). */
export function JsonLd({ data }: { data: unknown }) {
  return (
    <script
      type="application/ld+json"
      // JSON-LD must be raw JSON; "<" is escaped so content cannot close the script tag.
      dangerouslySetInnerHTML={{ __html: JSON.stringify(data).replace(/</g, "\\u003c") }}
    />
  );
}
