import assert from "node:assert/strict";
import { readFile, writeFile } from "node:fs/promises";
import { createRequire } from "node:module";
import ts from "typescript";
const require = createRequire(import.meta.url);
const { resolveRouteData } = require("next/dist/build/webpack/loaders/metadata/resolve-route-data.js");
const compile = async source => import(`data:text/javascript;base64,${Buffer.from(ts.transpileModule(source, { compilerOptions: { target:ts.ScriptTarget.ES2022, module:ts.ModuleKind.ES2022 } }).outputText).toString("base64")}`);
const stripImports = source => source.replace(/^import .*;\r?$/gm, "");
const seo = await compile('const siteBaseUrl="https://2blanguage.com"; const siteName="TOBE"; const serverGet=async()=>null; const getLocale=async()=>"fa";\n'+stripImports(await readFile(new URL("../lib/seoPolicy.ts", import.meta.url), "utf8")));
globalThis.__sitemapResolve = seo.resolveSeoSetting; globalThis.__sitemapDecode = seo.decodedSeoPath;
const stamp = "2026-12-01T10:15:00";
const fixtures = {
  Grammar:[{ slug:"present-simple", lastModified:stamp }, { slug:"private", isPublished:false }, { slug:"../dashboard" }],
  Articles:[{ slug:"آموزش", createdAt:stamp, thumbnailFile:"/uploads/a.jpg?size=2&v=1" }, { slug:"آموزش", createdAt:"invalid" }, { slug:"draft", isPublished:false }],
  PublicCourses:[{ id:1, lastModified:stamp }, { id:2, lastModified:stamp }, { id:3, isActive:false }, { id:1, lastModified:stamp }],
  Teachers:[{ id:7, photoUrl:"/uploads/teacher.jpg", lastModified:stamp }],
  "SeoSettings/sitemap":[{ id:1, routePath:"/courses/2", robotsIndex:false, isActive:true, priority:1 },
    { id:2, routePath:"/teachers/7", robotsIndex:true, isActive:true, canonicalPath:"/teachers", priority:1 }],
  "Vocabulary?languageId=1&page=1&pageSize=1":{ records:[], lastModified:stamp },
};
globalThis.__sitemapFixtures=fixtures;
let source = stripImports(await readFile(new URL("../app/sitemap.ts", import.meta.url), "utf8"));
source = 'const siteBaseUrl="https://2blanguage.com"; const decodedSeoPath=globalThis.__sitemapDecode; const resolveSeoSetting=globalThis.__sitemapResolve; const articleHref=slug=>"/articles/"+encodeURIComponent(slug); const serverGet=async(path,ttl)=>{ if(ttl!==0) throw new Error("Sitemap source must be fresh"); return globalThis.__sitemapFixtures[path] ?? null; }; const getPublishedFaqs=async(_,options)=>{ if(options.revalidate!==0 || !options.strict) throw new Error("Fresh complete FAQs required"); return []; };\n'+source;
const { default: sitemap } = await compile(source);
const first = await sitemap(); const second = await sitemap();
assert.deepEqual(first, second, "No request-generated lastmod timestamps");
assert.equal(new Set(first.map(x => new URL(x.url).href)).size, first.length);
assert(!first.some(x => /draft|private|dashboard|courses\/2|courses\/3|teachers\/7/.test(x.url)));
assert(!first.some(x => x.url.endsWith("/faq")));
assert(first.every(x => !x.alternates));
assert.equal(first.find(x => x.url.endsWith("/vocabulary")).lastModified, "2026-12-01T10:15:00.000Z");
assert.equal(first.find(x => x.url.endsWith("/courses/1")).lastModified, "2026-12-01T10:15:00.000Z");
assert.equal(first.find(x => x.url.endsWith("/about")).lastModified, undefined);
const xml = resolveRouteData(first, "sitemap");
assert(xml.includes('xmlns="http://www.sitemaps.org/schemas/sitemap/0.9"'));
assert(xml.includes('xmlns:image="http://www.google.com/schemas/sitemap-image/1.1"'));
assert(xml.includes("size=2&amp;v=1"));
assert(!xml.includes("Invalid Date"));
fixtures.Articles = [];
assert(!(await sitemap()).some(x => x.url.includes("/articles/")), "Unpublication visible on next request");
fixtures.Grammar = null;
await assert.rejects(sitemap, /inventory unavailable/);
if (process.env.SITEMAP_XML_OUTPUT) await writeFile(process.env.SITEMAP_XML_OUTPUT, xml);
console.log(`Sitemap regression passed: ${first.length} unique canonical URLs; real UTC dates, images, noindex/canonical filters, fresh reads and upstream failure handling.`);
