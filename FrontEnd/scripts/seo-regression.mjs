import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import ts from "typescript";

// Execute the actual centralized helpers, with a fixed origin for deterministic expectations.
let source = await readFile(new URL("../lib/jsonld.ts", import.meta.url), "utf8");
source = source.replace(/import .* from "@lib\/api";/, 'const siteBaseUrl = "https://2blanguage.com"; const siteName = "TOBE";');
const js = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ES2022 } }).outputText;
const ld = await import(`data:text/javascript;base64,${Buffer.from(js).toString("base64")}`);
assert.equal(ld.organizationLd()["@type"], "EducationalOrganization");
assert.equal(ld.organizationLd().url, "https://2blanguage.com");
for (const value of [-1, NaN, Infinity, null, undefined]) assert.equal(ld.offerLd(value), undefined);
assert.equal(ld.offerLd(150, "IRT").price, 1500);
assert.equal(ld.offerLd(150, "IRR").price, 150);
assert.equal(ld.offerLd(150, "invalid"), undefined);
assert.equal(ld.offerLd(0, "IRR").price, 0);
const course = ld.courseLd({ id: 8, name: "English A1", code: "EN", openClasses: [
  { id: 9, title: "Morning", seatsLeft: 0, feeAmount: 150, feeCurrency: "IRR", teacherName: "Public Teacher", deliveryMode: "online" },
  { id: 10, title: "Evening", seatsLeft: 4 },
] });
assert.equal(course.provider["@id"], ld.orgId);
assert.equal(course.hasCourseInstance[0].offers.availability, "https://schema.org/SoldOut");
assert.equal(course.hasCourseInstance[0].instructor.name, "Public Teacher");
assert.equal(course.hasCourseInstance[1].instructor, undefined);
assert.equal(course.hasCourseInstance[1].offers, undefined);
assert.equal(course.hasCourseInstance[1].startDate, undefined);
assert.equal(course.offers, undefined);
assert.equal(ld.courseLd({ id: 8, name: "Empty", code: "EN", openClasses: [] }).hasCourseInstance, undefined);
const crumbs = ld.breadcrumbLd([{ name: "Home", path: "/" }, { name: "Courses", path: "/courses" }]);
assert.deepEqual(crumbs.itemListElement.map(x => x.position), [1, 2]);
assert.equal(crumbs.itemListElement[1].item, "https://2blanguage.com/courses");
console.log("Structured data helper regression: passed (organization, course, instances, real offers, missing data, breadcrumbs).");

// Execute the actual metadata resolver with deterministic server dependencies.
let seoSource = await readFile(new URL("../lib/seo.ts", import.meta.url), "utf8");
seoSource = seoSource.replace(/^import .*;\r?$/gm, "");
seoSource = seoSource.replace(/^export (?:type )?\{.*\} from "@lib\/seoPolicy";\r?$/gm, "");
seoSource = (await readFile(new URL("../lib/seoPolicy.ts", import.meta.url), "utf8")) + "\n" + seoSource;
seoSource = 'const siteBaseUrl="https://2blanguage.com"; const siteName="TOBE"; const getLocale=async()=>"fa"; const serverGet=async()=>globalThis.__seoFixture ?? null;\n' + seoSource;
const seoJs = ts.transpileModule(seoSource, { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ES2022 } }).outputText;
const seo = await import(`data:text/javascript;base64,${Buffer.from(seoJs).toString("base64")}`);
const persian = "/articles/آموزش";
const rule = { id:1, routePath:persian, matchPrefix:false, isActive:true, robotsIndex:false, robotsFollow:true, priority:1 };
assert.equal(seo.resolveSeoSetting("/articles/"+encodeURIComponent("آموزش"), [rule]), rule);
assert.equal(seo.resolveSeoSetting("/articles/other", [rule]), undefined);
globalThis.__seoFixture = { ...rule, robotsIndex:true };
const enforced = await seo.publicMetadata(persian, { title:"Actual public title", robots:{ index:false, follow:true } });
assert.equal(enforced.robots.index, false, "page-level noindex cannot be overridden");
assert.equal(enforced.alternates.canonical, persian);
assert.equal(enforced.openGraph.title, "Actual public title");
assert.equal(enforced.twitter.title, "Actual public title");
delete globalThis.__seoFixture;
console.log("Metadata regression: encoded Persian paths, canonical, noindex precedence and social metadata passed.");

// Optional SSR acceptance against a running site. No browser JS is executed.
if (process.env.SEO_BASE_URL) {
  const base = process.env.SEO_BASE_URL.replace(/\/$/, "");
  const response = await fetch(`${base}/sitemap.xml`);
  assert.equal(response.status, 200, "sitemap must be available");
  const xml = await response.text();
  const urls = [...xml.matchAll(/<loc>(.*?)<\/loc>/g)].map(m => new URL(m[1]).pathname);
  assert(urls.includes("/"), "homepage in sitemap");
  const seen = new Set();
  for (const path of urls) {
    const page = await fetch(base + path, { headers: { "User-Agent": "Googlebot" } });
    assert.equal(page.status, 200, `${path}: SSR status`);
    const html = await page.text();
    assert(/<h1(?:\s|>)/.test(html), `${path}: SSR heading`);
    assert(!/<meta[^>]+name="robots"[^>]+content="[^"]*noindex/.test(html), `${path}: sitemap/noindex conflict`);
    assert(/<link[^>]+rel="canonical"[^>]+href="https:\/\/2blanguage.com/.test(html), `${path}: canonical origin`);
    assert(/property="og:title"/.test(html), `${path}: Open Graph`);
    assert(/name="twitter:card"/.test(html), `${path}: Twitter card`);
    for (const match of html.matchAll(/<script[^>]+type="application\/ld\+json"[^>]*>([\s\S]*?)<\/script>/g)) {
      const graph = JSON.parse(match[1]);
      assert.equal(graph["@context"], "https://schema.org");
      const visit = node => {
        if (!node || typeof node !== "object") return;
        const types = [node["@type"]].flat().filter(Boolean); types.forEach(t => seen.add(t));
        if (types.includes("Course")) assert(node.name && node.provider && node.url, `${path}: course fields`);
        if (types.includes("CourseInstance")) assert(node.name, `${path}: instance name`);
        if (types.includes("Offer")) assert(Number.isFinite(node.price) && node.price >= 0 && node.priceCurrency === "IRR", `${path}: valid public fee`);
        if (types.includes("Person")) assert(node.name, `${path}: person name`);
        if (types.includes("BlogPosting")) assert(node.headline && node.datePublished, `${path}: article fields`);
        if (types.includes("LearningResource")) assert(node.headline || node.name, `${path}: learning resource name`);
        if (types.includes("FAQPage")) assert(node.mainEntity?.length, `${path}: nonempty published FAQ`);
        if (types.includes("BreadcrumbList")) assert(node.itemListElement.every((x, i) => x.position === i + 1 && x.item), `${path}: breadcrumb fields`);
        Object.values(node).forEach(x => Array.isArray(x) ? x.forEach(visit) : visit(x));
      };
      visit(graph);
    }
  }
  console.log(`SSR acceptance: ${urls.length} public routes; schema types: ${[...seen].sort().join(", ")}`);
  if (process.env.SEO_REQUIRE_ALL_TYPES === "true") {
    for (const type of ["EducationalOrganization", "Course", "CourseInstance", "Offer", "Person", "BlogPosting", "LearningResource", "BreadcrumbList", "FAQPage"])
      assert(seen.has(type), `Missing populated public fixture for ${type}`);
  }
}
