/**
 * FAQ extraction for article pages (port of luca-dev's lib/blogFaq.ts).
 * Works on the rendered HTML of the Markdown body: a "## سوالات متداول" / "## FAQ" section whose questions are
 * "###" headings followed by answer paragraphs becomes FAQPage JSON-LD and a separate FAQ block on the page.
 */

export type FaqItem = { question: string; answer: string };

function decodeHtmlEntities(value: string): string {
  return value
    .replace(/&nbsp;/gi, " ")
    .replace(/&amp;/gi, "&")
    .replace(/&quot;/gi, '"')
    .replace(/&#39;/gi, "'")
    .replace(/&lt;/gi, "<")
    .replace(/&gt;/gi, ">")
    .replace(/\s+/g, " ")
    .trim();
}

function stripTags(html: string): string {
  return decodeHtmlEntities(html.replace(/<[^>]+>/g, " "));
}

function findFaqSectionBounds(html: string): { start: number; end: number } | null {
  const headingMatch = html.match(
    /<(h2|h3)[^>]*>\s*(?:<[^>]+>\s*)*(سوالات متداول|سؤالات متداول|پرسش‌های متداول|پرسش‌های پرتکرار|faq|frequently asked questions)\s*(?:<\/[^>]+>\s*)*<\/\1>/i
  );
  if (!headingMatch || headingMatch.index == null) return null;

  const afterHeading = headingMatch.index + headingMatch[0].length;
  const section = html.slice(afterHeading);
  const nextHeading = section.search(/<h2[^>]*>/i);
  const end = nextHeading >= 0 ? afterHeading + nextHeading : html.length;
  return { start: headingMatch.index, end };
}

/** Q/A pairs of the FAQ section (at most 12). */
export function extractFaqFromHtml(html?: string | null): FaqItem[] {
  if (!html?.trim()) return [];
  const bounds = findFaqSectionBounds(html);
  if (!bounds) return [];

  const faqBlock = html.slice(bounds.start, bounds.end);
  const questionRegex = /<(h3|h4|strong|b)[^>]*>([\s\S]*?)<\/\1>\s*(?:<(?:p|div)[^>]*>([\s\S]*?)<\/(?:p|div)>\s*)+/gi;

  const items: FaqItem[] = [];
  let match: RegExpExecArray | null;
  while ((match = questionRegex.exec(faqBlock)) !== null) {
    const question = stripTags(match[2] ?? "");
    const answer = [...match[0].matchAll(/<(?:p|div)[^>]*>([\s\S]*?)<\/(?:p|div)>/gi)]
      .map((m) => stripTags(m[1] ?? ""))
      .filter(Boolean)
      .join(" ")
      .trim();
    if (question && answer) items.push({ question, answer });
  }
  return items.slice(0, 12);
}

/** Removes the FAQ section so the page can render it once as its own block. */
export function stripFaqSectionFromHtml(html?: string | null): string {
  if (!html?.trim()) return html ?? "";
  const bounds = findFaqSectionBounds(html);
  if (!bounds) return html;
  return `${html.slice(0, bounds.start)}${html.slice(bounds.end)}`.trim();
}
