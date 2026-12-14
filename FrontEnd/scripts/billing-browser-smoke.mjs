import assert from "node:assert/strict";
import { chromium } from "playwright";
import { readFile } from "node:fs/promises";

// Same isolated host and fixture credentials as the scheduling browser test.
const API = "http://127.0.0.1:18080/api";
const SITE = "http://localhost:13000";
const password = process.env.PC02D_FIXTURE_PASSWORD;
assert.ok(password?.startsWith("PC02D-fixture-"), "isolated fixture credential required");
async function api(path, method = "GET", body, token) {
  const r = await fetch(API+path, {method, headers:{"Content-Type":"application/json",...(token?{Authorization:"Bearer "+token}:{})}, ...(body===undefined?{}:{body:JSON.stringify(body)})});
  const result = await r.json();
  assert.ok(r.ok && result.isSuccess, path+" "+r.status+": "+(result.error??""));
  return result.data;
}
const token=(await api("/Identity/login","POST",{email:"director@institute.local",password})).accessToken;
const date=days=>new Date(Date.now()+days*86400000).toISOString().slice(0,10);
const term=await api("/Terms","POST",{name:"PC03B term",code:"PC03BBROWSER",startDate:date(2),endDate:date(30)},token);
const program=await api("/Programs","POST",{name:"PC03B program",code:"PC03BBROWSER"},token);
const cls=await api("/Classes","POST",{title:"PC03B direct class",level:"A2",termId:term.id,programId:program.id,capacity:8,plannedSessionCount:2,sessionDurationMinutes:90},token);
const course=await api("/Courses","POST",{programId:program.id,name:"PC03B legacy",levelCode:"A1",defaultCapacity:8,defaultDurationMinutes:90},token);
const legacy=await api("/Courses/"+course.id+"/classes","POST",{termId:term.id},token);
const legacyPlan=await api("/FeePlans","PUT",{courseId:course.id,title:"Legacy protected",amount:700000,currency:"IRR"},token);
const browser=await chromium.launch({headless:true});
try {
  const page=await browser.newPage({viewport:{width:390,height:844},locale:"en-US"});
  page.setDefaultTimeout(30000);
  await page.goto(SITE+"/login");
  await page.locator('input[name="identifier"]').fill("director@institute.local");
  await page.locator('input[name="password"]').fill(password);
  await page.locator('button[type="submit"]').click();
  await page.waitForURL(/\/dashboard/);
  const title=page.getByTestId("fee-title"), amount=page.getByTestId("fee-amount"), save=page.getByTestId("save-fee");
  async function submit(expected) {
    const pending=page.waitForResponse(r=>r.url().endsWith("/auth/bff/FeePlans")&&r.request().method()==="PUT");
    await save.click();
    const res=await pending;
    assert.deepEqual(res.request().postDataJSON(),expected);
    assert.ok(res.ok());
    const body=await res.json();
    assert.ok(body.isSuccess);
    await title.waitFor({state:"hidden"});
    return body.data;
  }
  async function effective(id, source) {
    await page.getByTestId("resolve-class").selectOption(String(id));
    await page.locator('[data-testid="effective-fee"][data-source="'+source+'"]').waitFor();
    assert.equal((await api("/FeePlans/resolve?classId="+id,"GET",undefined,token)).source,source);
  }
  await page.goto(SITE+"/dashboard/fees?programId="+program.id);
  await page.locator('[data-testid="fee-program"] option[value="'+program.id+'"]').waitFor({state:"attached"});
  assert.equal(await page.getByTestId("fee-program").inputValue(),String(program.id));
  await title.fill("Default tuition");
  await amount.fill("-1000");
  assert.ok(await save.isDisabled());
  await amount.fill("۱٬۲۰۰٬۰۰۰٫۵۰");
  const defaultPlan=await submit({programId:program.id,termId:null,title:"Default tuition",amount:1200000.5,currency:"IRR"});
  await effective(cls.id,"Program");
  await page.getByTestId("new-fee").click();
  await page.getByTestId("fee-program").selectOption(String(program.id));
  await page.getByTestId("fee-term").selectOption(String(term.id));
  await title.fill("Term tuition");
  await amount.fill("1500000");
  await submit({programId:program.id,termId:term.id,title:"Term tuition",amount:1500000,currency:"IRR"});
  await effective(cls.id,"ProgramTerm");
  await page.goto(SITE+"/dashboard/fees?classId="+cls.id);
  await page.locator('[data-testid="fee-class"] option[value="'+cls.id+'"]').waitFor({state:"attached"});
  assert.equal(await page.getByTestId("fee-class").inputValue(),String(cls.id));
  await title.fill("Class override");
  await amount.fill("1700000");
  await submit({classId:cls.id,title:"Class override",amount:1700000,currency:"IRR"});
  await effective(cls.id,"Class");
  await effective(legacy.id,"Course");
  await page.getByTestId("fee-filter").selectOption("course");
  const legacyEdit=page.locator('[data-testid="edit-fee-'+legacyPlan.id+'"]:visible');
  await legacyEdit.waitFor();
  assert.ok(await legacyEdit.isDisabled());
  await page.goto(SITE+"/dashboard/fees?courseId="+course.id);
  await page.locator('[data-testid="edit-fee-'+legacyPlan.id+'"]:visible').waitFor();
  assert.equal(await page.getByTestId("fee-filter").inputValue(),"course");
  assert.equal(await page.getByTestId("save-fee").isVisible(),false);
  // Old deep links cannot open a write form or change the legacy tariff.
  await page.goto(SITE+"/dashboard/fees?programId="+program.id);
  await page.getByTestId("replace-fee").waitFor();
  await title.fill("Revised default");
  await amount.fill("1250000");
  assert.ok(await save.isDisabled());
  await page.getByTestId("replace-fee").check();
  const revised=await submit({programId:program.id,termId:null,title:"Revised default",amount:1250000,currency:"IRR"});
  assert.equal(revised.id,defaultPlan.id);
  const stored=await api("/FeePlans?courseId="+course.id,"GET",undefined,token);
  assert.equal(stored.length,1);assert.equal(stored[0].id,legacyPlan.id);assert.equal(stored[0].amount,700000);
  const overflow=await page.evaluate(()=>document.documentElement.scrollWidth-document.documentElement.clientWidth);
  assert.ok(overflow<=1,"mobile horizontal overflow: "+overflow);
  console.log("PC03B_BROWSER_REAL_API_COMPLETE: program, term, class and legacy fee management");

  // Extend the same disposable browser/API/PG session; no additional build or gateway.
  const student = await api("/Users","POST",{email:"pc03d-browser-student@example.invalid",fullName:"PC03D Synthetic Student",password:"Fixture#12345",role:"Student",isForeignNational:true,username:"pc03d.browser.student"},token);
  const enrollment = await api("/Classes/"+cls.id+"/enroll","POST",{studentUserId:student.id},token);
  const invoice = await api("/Invoices","POST",{enrollmentId:enrollment.id},token);
  assert.equal(invoice.totalAmount,1700000);
  await api("/Invoices/"+invoice.id+"/discount","PUT",{discountAmount:200000,reason:"Synthetic discount"},token);
  await api("/Invoices/"+invoice.id+"/payments","POST",{amount:500000,method:"Cash"},token);
  const report=await api("/Invoices/revenue?termId="+term.id,"GET",undefined,token);
  const group=report.byProgram.find(p=>p.programId===program.id);
  assert.deepEqual(group,{programId:program.id,programName:program.name,invoiced:1500000,collected:500000,outstanding:1000000,invoiceCount:1});
  await page.goto(SITE+"/dashboard/revenue");
  await page.locator('[data-testid="revenue-term"] option[value="'+term.id+'"]').waitFor({state:"attached"});
  await page.getByTestId("revenue-term").selectOption(String(term.id));
  await page.locator('[data-testid="revenue-program-'+program.id+'"]:visible').waitFor();
  const downloadPromise=page.waitForEvent("download");
  await page.getByTestId("revenue-export").click();
  const csv=await readFile(await (await downloadPromise).path(),"utf8");
  assert.ok(csv.includes("Program ID,Program,Invoiced,Collected,Outstanding,Invoices"));
  assert.ok(csv.includes(program.id+","+program.name+",1500000,500000,1000000,1"));
  const revenueOverflow=await page.evaluate(()=>document.documentElement.scrollWidth-document.documentElement.clientWidth);
  assert.ok(revenueOverflow<=1,"mobile revenue overflow: "+revenueOverflow);
  console.log("PC03D_BROWSER_PROGRAM_REVENUE_COMPLETE: real API, mobile report and CSV");
} finally { await browser.close(); }
