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
