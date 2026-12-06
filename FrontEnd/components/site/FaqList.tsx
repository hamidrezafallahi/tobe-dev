import ResponsiveList from "@components/ui/ResponsiveList";
import { Icon } from "@components/ui/kit";
import type { Faq } from "@models/siteContent";

type FaqItem = Pick<Faq, "id" | "question" | "answer">;

/** schema.org FAQPage data; render it with <JsonLd> on one page only (/faq) to avoid duplicates. */
export function faqPageLd(items: FaqItem[]) {
  return {
    "@context": "https://schema.org",
    "@type": "FAQPage",
    mainEntity: items.map((f) => ({
      "@type": "Question",
      name: f.question,
      acceptedAnswer: { "@type": "Answer", text: f.answer },
    })),
  };
}

/** FAQ accordion uses native <details> for keyboard and screen-reader access. */
export default function FaqList({ items, openFirst = true }: { items: FaqItem[]; openFirst?: boolean }) {
  if (!items.length) return null;
  return (
    <div className="faq">
      <ResponsiveList>{items.map((f, i) => (
        <details key={f.id} open={openFirst && i === 0}>
          <summary>
            {f.question}
            <span className="pm" aria-hidden="true">
              <Icon name="plus" size="s" />
            </span>
          </summary>
          <p className="ans">{f.answer}</p>
        </details>
      ))}</ResponsiveList>
    </div>
  );
}
