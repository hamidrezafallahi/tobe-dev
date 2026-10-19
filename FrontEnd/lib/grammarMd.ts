/**
 * Markdown → HTML for public grammar lessons (escapes first, so authored text cannot inject HTML).
 * Supports headings (with ids for the table of contents), lists, blockquote (structure formulas),
 * pipe tables, bold/italic/code/links, and ✓ / ✗ example lines.
 */

export type TocItem = { id: string; text: string; level: 2 | 3 };

function escape(s: string) {
  return s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
}

function inline(s: string) {
  return s
    .replace(/\*\*(.+?)\*\*/g, "<strong>$1</strong>")
    .replace(/(^|[^*])\*(?!\s)(.+?)\*(?!\*)/g, "$1<em>$2</em>")
    .replace(/`([^`]+)`/g, "<code>$1</code>")
    .replace(/\[([^\]]+)\]\((https?:\/\/[^)\s]+)\)/g, '<a href="$2" rel="noopener noreferrer" target="_blank">$1</a>')
    .replace(/\[([^\]]+)\]\((\/[^)\s]*)\)/g, '<a href="$2">$1</a>');
}

const latinHeavy = (s: string) => {
  const latin = (s.match(/[A-Za-z]/g) ?? []).length;
  const fa = (s.match(/[؀-ۿ]/g) ?? []).length;
  return latin > fa;
};

function slugify(text: string, used: Set<string>) {
  let base = text
    .toLowerCase()
    .replace(/<[^>]+>/g, "")
    .replace(/[^a-z0-9؀-ۿ\s-]/g, "")
    .trim()
    .replace(/\s+/g, "-")
    .slice(0, 60) || "section";
  let id = base;
  let n = 2;
  while (used.has(id)) id = `${base}-${n++}`;
  used.add(id);
  return id;
}

export function renderLesson(source: string): { html: string; toc: TocItem[] } {
  const toc: TocItem[] = [];
  const used = new Set<string>();
  const lines = escape(source.replace(/\r\n/g, "\n")).split("\n");
  const out: string[] = [];
  let para: string[] = [];
  let list: { ordered: boolean; items: string[] } | null = null;
  let table: string[][] | null = null;

  const flushPara = () => {
    if (para.length) {
      const text = para.join(" ");
      out.push(`<p${latinHeavy(text) ? ' dir="ltr" class="lat ltr"' : ""}>${inline(text)}</p>`);
      para = [];
    }
  };
  const flushList = () => {
    if (list) {
      const tag = list.ordered ? "ol" : "ul";
      out.push(`<${tag}>${list.items.map((i) => `<li${latinHeavy(i) ? ' dir="ltr"' : ""}>${inline(i)}</li>`).join("")}</${tag}>`);
      list = null;
    }
  };
  const flushTable = () => {
    if (table && table.length) {
      const [head, ...body] = table;
      out.push(
        `<div class="tbl-w"><table class="tbl"><thead><tr>${head.map((h) => `<th>${inline(h)}</th>`).join("")}</tr></thead><tbody>${body
          .map((r) => `<tr>${r.map((c) => `<td${latinHeavy(c) ? ' class="lat ltr"' : ""}>${inline(c)}</td>`).join("")}</tr>`)
          .join("")}</tbody></table></div>`
      );
    }
    table = null;
  };
  const flushAll = () => {
    flushPara();
    flushList();
    flushTable();
  };

  for (const raw of lines) {
    const line = raw.trimEnd();
    const h = /^(#{1,3})\s+(.+)$/.exec(line);
    if (h) {
      flushAll();
      const level = Math.max(2, h[1].length) as 2 | 3;
      const text = h[2].trim();
      const id = slugify(text, used);
      toc.push({ id, text: text.replace(/\*\*/g, ""), level });
      out.push(`<h${level} id="${id}">${inline(text)}</h${level}>`);
      continue;
    }
    if (/^\|.*\|$/.test(line.trim())) {
      flushPara();
      flushList();
      const cells = line.trim().slice(1, -1).split("|").map((c) => c.trim());
      if (cells.every((c) => /^:?-{2,}:?$/.test(c))) continue;
      table = table ?? [];
      table.push(cells);
      continue;
    } else if (table) flushTable();

    const quote = /^&gt;\s?(.*)$/.exec(line);
    if (quote) {
      flushAll();
      out.push(`<blockquote${latinHeavy(quote[1]) ? ' dir="ltr" class="lat"' : ""}>${inline(quote[1])}</blockquote>`);
      continue;
    }
    const mark = /^(✓|✔|✗|✘|×)\s+(.+)$/.exec(line.trim());
    if (mark) {
      flushAll();
      const ok = mark[1] === "✓" || mark[1] === "✔";
      out.push(
        `<p class="ex-line ${ok ? "ok" : "bad"}"><span aria-label="${ok ? "درست" : "نادرست"}">${ok ? "✓" : "✗"}</span> <span${latinHeavy(mark[2]) ? ' dir="ltr" class="lat"' : ""}>${inline(mark[2])}</span></p>`
      );
      continue;
    }
    const li = /^(\s*)([-*•]|\d+[.)])\s+(.+)$/.exec(line);
    if (li) {
      flushPara();
      const ordered = /\d/.test(li[2]);
      if (!list || list.ordered !== ordered) {
        flushList();
        list = { ordered, items: [] };
      }
      list.items.push(li[3]);
      continue;
    }
    if (!line.trim()) {
      flushAll();
      continue;
    }
    flushList();
    para.push(line.trim());
  }
  flushAll();
  return { html: out.join("\n"), toc };
}
