import { join } from "node:path";
import assert from "node:assert/strict";
import { readFile, writeFile } from "node:fs/promises";
const f=JSON.parse(await readFile(join(process.env.PC02D_FIXTURE_DIR ?? "/tmp", "pc04d-seo-fixture.json"),"utf8"));
const password=process.env.PC02D_FIXTURE_PASSWORD;
assert.ok(password?.startsWith("PC02D-fixture-"));
const api="http://127.0.0.1:18080/api", site="http://localhost:13000";
const request=path=>fetch(site+path,{redirect:"manual",headers:{"User-Agent":"Googlebot"}});
let token;
async function call(path,method="GET",body){
  const res=await fetch(api+path,{method,headers:{"Content-Type":"application/json",...(token?{Authorization:"Bearer "+token}:{})},...(body===undefined?{}:{body:JSON.stringify(body)})});
  const result=await res.json();
  assert.ok(res.ok&&result.isSuccess,path+" "+res.status);
  return result.data;
}
if(process.argv[2]==="prepare"){
  // Synthetic only: this simulates a retired compatibility catalog, not physical DDL.
  // Leave the existing public courses published initially to test the runtime refusal.
  await writeFile(join(process.env.PC02D_FIXTURE_DIR ?? "/tmp", "pc06d-route-manifest.json"),JSON.stringify({
    version:1,sourceFingerprint:"a".repeat(64),reviewFingerprint:"b".repeat(64),
    routes:[{courseId:f.moved,programId:f.program,language:"English",level:"A1"}]
  }),{mode:0o600});
}else{
  const blocked=await request("/courses/"+f.moved);
  assert.ok(blocked.status>=500,"final mode must refuse a still-live catalog: "+blocked.status);
  token=(await call("/Identity/login","POST",{email:"director@institute.local",password})).accessToken;
  for(const c of await call("/PublicCourses")){
    await call("/PublicCourses/"+c.id+"/profile","PUT",{language:c.language,isPublished:false});
  }
  assert.equal((await call("/PublicCourses")).length,0);
  await call("/PublicPrograms/"+f.program+"/profile","PUT",{language:"English",shortDescription:"Reviewed final target",isPublished:true});
  assert.equal((await fetch(api+"/PublicCourses/"+f.moved)).status,404);
  const moved=await request("/courses/"+f.moved);
  assert.equal(moved.status,308);
  assert.equal(new URL(moved.headers.get("location"),site).pathname,"/programs/"+f.program);
  const catalog=await request("/courses?level=A1&lang=English&next=https%3A%2F%2Fevil.invalid");
  assert.equal(catalog.status,308);
  const location=new URL(catalog.headers.get("location"),site);
  assert.equal(location.pathname,"/programs");
  assert.equal(location.searchParams.get("level"),"A1");
  assert.equal(location.searchParams.get("lang"),"English");
  assert.equal(location.searchParams.has("next"),false);
  assert.equal((await request("/courses/"+f.retained)).status,404);
  const target=await request("/programs/"+f.program);
  assert.equal(target.status,200);
  assert.match(await target.text(),new RegExp('rel="canonical"[^>]+/programs/'+f.program+'"'));
  const sitemap=await request("/sitemap.xml");assert.equal(sitemap.status,200);
  const xml=await sitemap.text();assert.ok(xml.includes("/programs/"+f.program+"</loc>"));
  assert.ok(!xml.includes("/courses</loc>"));assert.ok(!xml.includes("/courses/"));
  await call("/PublicPrograms/"+f.program+"/profile","PUT",{language:"English",isPublished:false});
  const unavailable=await request("/courses/"+f.moved);
  assert.ok(unavailable.status>=500,"unavailable mapped target must not redirect or claim missing legacy source");
  console.log("PC06D_FINAL_HTTP_COMPLETE: retired-catalog guard, durable 308, unknown 404, query, sitemap, target outage");
}
