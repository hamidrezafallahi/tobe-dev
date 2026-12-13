import type { ProgramDetail, ProgramCard } from "./programPublic";
type LegacyCard = {id:number;programId?:number|null;openClassCount:number;language:string;levelCode:string};
// Empty or malformed configuration never retires a URL. Conflicting/duplicate mappings fail closed.
export function reviewedRedirects(raw:string|undefined):Map<number,number> {
  const result=new Map<number,number>();
  if(!raw?.trim())return result;
  for(const entry of raw.split(",")){
    const pair=/^([1-9]\d{0,9}):([1-9]\d{0,9})$/.exec(entry.trim());
    if(!pair)return new Map();
    const [source,target]=pair.slice(1).map(Number);
    if(source>2147483647||target>2147483647||result.has(source))return new Map();
    result.set(source,target);
  }
  return result;
}
export function legacyTarget(course:LegacyCard, programs:ProgramCard[]|null, map:ReadonlyMap<number,number>):number|null {
  const id=map.get(course.id);
  if(!id||course.programId!==id||course.openClassCount!==0)return null;
  const program=programs?.find(p=>p.id===id);
  // Do not redirect to unrelated language, missing level, unpublished or empty offerings.
  return program&&program.language.trim().toLowerCase()===course.language.trim().toLowerCase()&&program.levels.includes(course.levelCode)?id:null;
}
export function programStructuredData(p:ProgramDetail,base:string,provider:string,labels:{home:string;programs:string}){
  const url=base+"/programs/"+p.id;
  return {"@context":"https://schema.org","@graph":[
    {"@type":"BreadcrumbList",itemListElement:[{"@type":"ListItem",position:1,name:labels.home,item:base},{"@type":"ListItem",position:2,name:labels.programs,item:base+"/programs"},{"@type":"ListItem",position:3,name:p.name,item:url}]},
    {"@type":"Course","@id":url+"#program",name:p.name,description:p.shortDescription||p.description||undefined,url,
      provider:{"@type":"EducationalOrganization",name:provider,url:base},
      hasCourseInstance:p.openClasses.map(c=>({"@type":"CourseInstance","@id":url+"#class-"+c.id,name:c.title,url:url+"#class-"+c.id,
        educationalLevel:c.level,courseMode:c.deliveryMode==="InPerson"?"Onsite":c.deliveryMode==="Online"?"Online":c.deliveryMode,
        courseWorkload:c.sessionCount!=null&&c.durationMinutes!=null?`${c.sessionCount} sessions × ${c.durationMinutes} minutes`:undefined,
        ...(c.teacherName?{instructor:{"@type":"Person",name:c.teacherName,...(c.teacherProfileId?{url:base+"/teachers/"+c.teacherProfileId}:{})}}:{}),
        ...(c.feeAmount!=null&&c.feeCurrency?{offers:{"@type":"Offer",price:c.feeAmount,priceCurrency:c.feeCurrency,url:url+"#class-"+c.id}}:{})
      }))}
  ]};
}
export function catalogClassHref(c:{classId:number;programId?:number|null;courseId?:number|null;seatsLeft:number}):string|undefined {
  // A mapped legacy class is still offered on its course page until actual detachment.
  return c.courseId ? `/courses/${c.courseId}` : c.programId ? `/programs/${c.programId}${c.seatsLeft>0?"#class-"+c.classId:""}` : undefined;
}


export type ApprovedLegacyRoute = { courseId: number; programId: number; language: string; level: string };
export type LegacyRouteManifest = { version: 1; sourceFingerprint: string; reviewFingerprint: string; routes: ApprovedLegacyRoute[] };
const positiveId = (v: unknown): v is number => typeof v === "number" && Number.isInteger(v) && v > 0 && v <= 2147483647;
const fingerprint = (v: unknown) => typeof v === "string" && /^[0-9a-f]{64}$/.test(v);
const object = (v: unknown): v is Record<string, unknown> => typeof v === "object" && v !== null && !Array.isArray(v);
const keys = (v: Record<string, unknown>, expected: string[]) => Object.keys(v).sort().join(",") === expected.sort().join(",");
export function parseLegacyRouteManifest(raw: string): LegacyRouteManifest | null {
  try {
    const v: unknown = JSON.parse(raw);
    if (!object(v) || !keys(v, ["version","sourceFingerprint","reviewFingerprint","routes"]) ||
        v.version !== 1 || !fingerprint(v.sourceFingerprint) || !fingerprint(v.reviewFingerprint) || !Array.isArray(v.routes)) return null;
    const seen = new Set<number>();
    for (const row of v.routes) {
      if (!object(row) || !keys(row, ["courseId","programId","language","level"]) ||
          !positiveId(row.courseId) || !positiveId(row.programId) || seen.has(row.courseId) ||
          typeof row.language !== "string" || !row.language.trim() || row.language.length > 60 ||
          typeof row.level !== "string" || !row.level.trim() || row.level.length > 50) return null;
      seen.add(row.courseId);
    }
    return v as unknown as LegacyRouteManifest;
  } catch { return null; }
}

// The reviewed level was verified at cutover. A temporary lack of open classes at that
// level must not break an already-permanent URL. Still require the published target
// to exist and retain its reviewed language; never fall back to a different Program.
export function finalLegacyTarget(id: number, manifest: LegacyRouteManifest, programs: ProgramCard[] | null): number | null {
  const route = manifest.routes.find(r => r.courseId === id);
  if (!route) return null;
  if (!programs) throw new Error("Published program catalog unavailable for legacy route.");
  const target = programs.find(p => p.id === route.programId);
  if (!target || target.language.trim().toLowerCase() !== route.language.trim().toLowerCase())
    throw new Error("Approved legacy route target is unavailable or changed.");
  return target.id;
}

export function retiredCatalogHref(query: { level?: unknown; lang?: unknown }): string {
  const params = new URLSearchParams();
  if (typeof query.level === "string" && /^[A-Za-z0-9+-]{1,20}$/.test(query.level)) params.set("level",query.level);
  if (typeof query.lang === "string" && query.lang.trim() && query.lang.length <= 60 && !/[\u0000-\u001f\u007f]/.test(query.lang)) params.set("lang",query.lang);
  const suffix = params.toString();
  return "/programs" + (suffix ? "?" + suffix : "");
}
