import { join } from "node:path";
// Seed only the existing disposable browser API before the Next process starts.
// stdout is the reviewed redirect configuration for this synthetic fixture.
import assert from "node:assert/strict";
import {writeFile} from "node:fs/promises";
const password=process.env.PC02D_FIXTURE_PASSWORD;
assert.ok(password?.startsWith("PC02D-fixture-"));
const API="http://127.0.0.1:18080/api";
let token;
async function api(path,method="GET",body){
 const res=await fetch(API+path,{method,headers:{"Content-Type":"application/json",...(token?{Authorization:"Bearer "+token}:{})},...(body===undefined?{}:{body:JSON.stringify(body)})});
 const json=await res.json();assert.ok(res.ok&&json.isSuccess,path+" "+res.status);return json.data;
}
token=(await api("/Identity/login","POST",{email:"director@institute.local",password})).accessToken;
const teacher=(await api("/Users?role=Teacher")).find(u=>u.isActive);
const date=d=>new Date(Date.now()+d*86400000).toISOString().slice(0,10);
const term=await api("/Terms","POST",{name:"PC04D fixture",code:"PC04DSEO",startDate:date(1),endDate:date(30)});
const program=await api("/Programs","POST",{name:"PC04D Reviewed destination",code:"PC04DSEO"});
const draft=await api("/Programs","POST",{name:"PC04D Hidden destination",code:"PC04DDRAFT"});
await api("/PublicPrograms/"+program.id+"/profile","PUT",{language:"English",shortDescription:"Reviewed fixture",isPublished:true});
const cls=await api("/Classes","POST",{title:"PC04D A1",level:"A1",programId:program.id,termId:term.id,teacherUserId:teacher.id,capacity:8,plannedSessionCount:16,sessionDurationMinutes:60});
async function course(name,pid=program.id){
 const c=await api("/Courses","POST",{programId:pid,name,levelCode:"A1",defaultCapacity:8,defaultDurationMinutes:60});
 await api("/PublicCourses/"+c.id+"/profile","PUT",{language:"English",shortDescription:name,teachingModes:["Group"],isPublished:true});
 return c;
}
const moved=await course("PC04D moved"), retained=await course("PC04D retained"), active=await course("PC04D active"), blocked=await course("PC04D blocked",draft.id);
await api("/Courses/"+active.id+"/classes","POST",{termId:term.id,teacherUserId:teacher.id});
await writeFile(join(process.env.PC02D_FIXTURE_DIR ?? "/tmp", "pc04d-seo-fixture.json"),JSON.stringify({program:program.id,draft:draft.id,cls:cls.id,moved:moved.id,retained:retained.id,active:active.id,blocked:blocked.id}));
console.log([moved.id+":"+program.id,active.id+":"+program.id,blocked.id+":"+draft.id].join(","));
