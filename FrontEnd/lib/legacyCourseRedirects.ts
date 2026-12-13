import "server-only";
import { serverGet } from "@lib/serverApi";
import { reviewedRedirects, legacyTarget } from "@lib/programSeo";
import type { ProgramCard } from "@lib/programPublic";
import type { PublicCourseCard } from "@models/index";

export async function legacyRedirectMap(courses:PublicCourseCard[]|null, programs?:ProgramCard[]|null){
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
