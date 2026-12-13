import "server-only";
import { readFile } from "node:fs/promises";
import { serverGet } from "@lib/serverApi";
import { reviewedRedirects, legacyTarget, parseLegacyRouteManifest, finalLegacyTarget, type LegacyRouteManifest } from "@lib/programSeo";
import type { ProgramCard } from "@lib/programPublic";
import type { PublicCourseCard } from "@models/index";

export function finalLegacyMode() {
  return process.env.LEGACY_COURSE_REDIRECT_MODE === "final";
}

// Final mode must be explicitly activated on a coordinated release. Require a successful
// empty compatibility catalog, not a 404, timeout, or merely an empty environment variable.
export async function finalLegacyManifest(courses?: PublicCourseCard[] | null): Promise<LegacyRouteManifest | null> {
  if (!finalLegacyMode()) return null;
  const path = process.env.LEGACY_COURSE_REDIRECT_MANIFEST;
  if (!path) throw new Error("Final legacy route manifest is required.");
  const manifest = parseLegacyRouteManifest(await readFile(path, "utf8"));
  if (!manifest) throw new Error("Invalid final legacy route manifest.");
  const legacy = courses === undefined ? await serverGet<PublicCourseCard[]>("PublicCourses", 0) : courses;
  if (!Array.isArray(legacy) || legacy.length !== 0)
    throw new Error("Final legacy redirects require a successfully retired public course catalog.");
  return manifest;
}

export async function legacyRedirectMap(courses:PublicCourseCard[]|null, programs?:ProgramCard[]|null){
  const final = await finalLegacyManifest(courses);
  if (final) return new Map<number,number>(); // no operational Course cards in final mode
  const approved=reviewedRedirects(process.env.LEGACY_COURSE_REDIRECTS);
  const result=new Map<number,number>();
  if(!approved.size||!courses?.length)return result;
  const published=programs===undefined?await serverGet<ProgramCard[]>("PublicPrograms",0):programs;
  for(const c of courses){const target=legacyTarget(c,published,approved);if(target!==null)result.set(c.id,target);}
  return result;
}
export async function legacyRedirectFor(id:number){
  const approved=reviewedRedirects(process.env.LEGACY_COURSE_REDIRECTS);
  if(!approved.has(id))return null;
  return (await legacyRedirectMap(await serverGet<PublicCourseCard[]>("PublicCourses",0))).get(id)??null;
}
export async function finalLegacyRedirectFor(id: number): Promise<number | null> {
  const manifest = await finalLegacyManifest();
  if (!manifest || !manifest.routes.some(r => r.courseId === id)) return null;
  return finalLegacyTarget(id, manifest, await serverGet<ProgramCard[]>("PublicPrograms",0));
}
