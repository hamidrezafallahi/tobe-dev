import assert from "node:assert/strict";
import { chromium } from "playwright";
const API="http://127.0.0.1:18080/api", SITE="http://localhost:13000";
const password=process.env.PC02D_FIXTURE_PASSWORD;
assert.ok(password?.startsWith("PC02D-fixture-"),"isolated fixture credential required");
async function api(path,method="GET",body,token){
  const res=await fetch(API+path,{method,headers:{"Content-Type":"application/json",...(token?{Authorization:"Bearer "+token}:{})},...(body===undefined?{}:{body:JSON.stringify(body)})});
  const result=await res.json();assert.ok(res.ok&&result.isSuccess,path+" "+res.status+": "+(result.error??""));return result.data;
}
const token=(await api("/Identity/login","POST",{email:"director@institute.local",password})).accessToken;
const teacher=(await api("/Users?role=Teacher","GET",undefined,token)).find(u=>u.isActive);
assert.ok(teacher);
const date=d=>new Date(Date.now()+d*86400000).toISOString().slice(0,10);
const term=await api("/Terms","POST",{name:"PC04B term",code:"PC04BBROWSER",startDate:date(2),endDate:date(30)},token);
const program=await api("/Programs","POST",{name:"PC04B public program",code:"PC04BBROWSER",description:"PRIVATE-PC04B-INTERNAL-DESCRIPTION"},token);
const makeClass=(level,count,duration)=>api("/Classes","POST",{title:"PC04B "+level,level,termId:term.id,programId:program.id,teacherUserId:teacher.id,capacity:8,plannedSessionCount:count,sessionDurationMinutes:duration,syllabusSummary:"PC04B syllabus "+level},token);
const a=await makeClass("A1",16,60),b=await makeClass("A2",24,90),c=await makeClass("B1",20,90);
await api("/FeePlans","PUT",{classId:a.id,title:"Paid",amount:1234567.5},token);
await api("/FeePlans","PUT",{classId:b.id,title:"Free",amount:0},token);
await api("/Schedules","POST",{classId:a.id,dayOfWeek:1,startTime:"10:00:00",endTime:"11:00:00"},token);
const browser=await chromium.launch({headless:true});
try {
 const admin=await browser.newPage({viewport:{width:390,height:844},locale:"en-US"});admin.setDefaultTimeout(30000);
 const visitor=await browser.newPage({viewport:{width:390,height:844},locale:"en-US"});visitor.setDefaultTimeout(30000);
 await visitor.context().addCookies([{name:"li_locale",value:"en",url:SITE}]);
 await visitor.goto(SITE+"/programs");
 assert.equal(await visitor.getByTestId("public-program-"+program.id).count(),0);
 assert.equal((await fetch(API+"/PublicPrograms/"+program.id)).status,404);
 await admin.goto(SITE+"/login");
 await admin.locator('input[name="identifier"]').fill("director@institute.local");
 await admin.locator('input[name="password"]').fill(password);
 await admin.locator('button[type="submit"]').click();await admin.waitForURL(/\/dashboard/);
 await admin.goto(SITE+"/dashboard/program-pages?program="+program.id);
 await admin.getByTestId("program-profile-form").waitFor();
 const language=admin.getByTestId("program-language"),publish=admin.getByTestId("program-publish"),save=admin.getByTestId("program-save");
 await publish.check();assert.ok(await save.isDisabled());
 await language.fill("English");await admin.getByTestId("program-summary").fill("Public PC04B summary");
 await admin.getByTestId("program-description").fill("Public PC04B introduction");
 await admin.getByTestId("program-image").fill("javascript:alert(1)");assert.ok(await save.isDisabled());
 await admin.getByTestId("program-image").fill("");
 async function commit(expected){
   const pending=admin.waitForResponse(r=>r.url().endsWith("/auth/bff/PublicPrograms/"+program.id+"/profile")&&r.request().method()==="PUT");
   await save.click();const res=await pending;assert.ok(res.ok());assert.equal(res.request().postDataJSON().isPublished,expected);assert.ok((await res.json()).isSuccess);
 }
 await commit(true);
 await visitor.goto(SITE+"/programs");
 await visitor.getByTestId("public-program-"+program.id).waitFor();
 await visitor.getByTestId("program-level-filter").selectOption("A2");
 await visitor.getByTestId("public-program-"+program.id).waitFor();
 await visitor.goto(SITE+"/programs/"+program.id);
 assert.ok((await visitor.locator("main").innerText()).includes("Public PC04B introduction"));
 assert.ok(!(await visitor.locator("main").innerText()).includes("PRIVATE-PC04B-INTERNAL-DESCRIPTION"));
 for(const row of [a,b,c]) await visitor.getByTestId("public-program-class-"+row.id).waitFor();
 assert.match(await visitor.getByTestId("program-fee-"+a.id).innerText(),/1,234,567\.5/);
 assert.equal((await visitor.getByTestId("program-fee-"+b.id).innerText()).trim(),"Free");
 assert.equal((await visitor.getByTestId("program-fee-"+c.id).innerText()).trim(),"Tuition not specified");
 assert.match(await visitor.getByTestId("public-program-class-"+a.id).innerText(),/16 sessions/);
 assert.match(await visitor.getByTestId("public-program-class-"+a.id).innerText(),/60 minutes/);
 assert.match(await visitor.getByTestId("public-program-class-"+a.id).innerText(),/10:00.*11:00/);
 assert.equal(await visitor.locator('link[rel="canonical"]').getAttribute("href").then(x=>new URL(x,SITE).pathname),"/programs/"+program.id);
 assert.ok(await visitor.evaluate(()=>document.documentElement.scrollWidth-document.documentElement.clientWidth)<=1);
 await publish.uncheck();await commit(false);
 assert.equal((await fetch(API+"/PublicPrograms/"+program.id)).status,404);
 await visitor.goto(SITE+"/programs");assert.equal(await visitor.getByTestId("public-program-"+program.id).count(),0);
 const gone=await visitor.goto(SITE+"/programs/"+program.id);
 assert.equal(await visitor.getByTestId("public-program-class-"+a.id).count(),0);
 assert.ok(gone.status()===404 || (await visitor.locator('meta[name="robots"]').getAttribute("content"))?.includes("noindex"));
 console.log("PC04B_PUBLIC_PROGRAM_BROWSER_COMPLETE: draft, publish, actual classes and tuition, unpublish");
} finally {await browser.close();}
