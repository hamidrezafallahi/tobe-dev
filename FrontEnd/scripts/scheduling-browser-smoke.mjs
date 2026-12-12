import assert from "node:assert/strict";
import { chromium } from "playwright";

// This test must never write to an externally supplied deployment.
const API = "http://127.0.0.1:18080/api";
const SITE = "http://localhost:13000";
const password = process.env.PC02D_FIXTURE_PASSWORD;
assert.ok(password && password.startsWith("PC02D-fixture-"), "isolated fixture credential required");
async function api(path, method = "GET", body, token) {
  const r = await fetch(API + path, { method, headers: { "Content-Type": "application/json", ...(token ? { Authorization: "Bearer " + token } : {}) }, ...(body === undefined ? {} : {body:JSON.stringify(body)}) });
  const result = await r.json();
  assert.ok(r.ok && result.isSuccess, path + " returned " + r.status + ": " + (result.error ?? ""));
  return result.data;
}
const token = (await api("/Identity/login", "POST", { email:"director@institute.local", password })).accessToken;
const date = days => new Date(Date.now() + days*86400000).toISOString().slice(0,10);
const start = date(2), end = date(30);
const term = await api("/Terms","POST",{ name:"PC02D browser term",code:"PC02DBROWSER",startDate:start,endDate:end },token);
const program = await api("/Programs","POST",{name:"PC02D browser program",code:"PC02DBROWSER"},token);
const cls = await api("/Classes","POST",{title:"PC02D browser class",level:"A2",termId:term.id,programId:program.id,capacity:8,plannedSessionCount:2,sessionDurationMinutes:90},token);
await api("/Schedules","POST",{classId:cls.id,dayOfWeek:new Date(start+"T00:00:00Z").getUTCDay(),startTime:"10:00:00",endTime:"11:30:00"},token);
const browser = await chromium.launch({ headless:true });
try {
  const page = await browser.newPage({ viewport:{width:390,height:844}, locale:"en-US" });
  page.setDefaultTimeout(30000);
  await page.goto(SITE+"/login");
  await page.locator('input[name="identifier"]').fill("director@institute.local");
  await page.locator('input[name="password"]').fill(password);
  await page.locator('button[type="submit"]').click();
  await page.waitForURL(/\/dashboard/);
  await page.goto(SITE+"/dashboard/schedules");
  await page.locator('[data-testid="schedule-class"]').selectOption(String(cls.id));
  const readNumber = async key => Number((await page.getByTestId(key).innerText()).replace(/[۰-۹٠-٩]/g,c=>String(c.charCodeAt(0)-(c.charCodeAt(0)>=1776?1776:1632))).trim());
  await page.waitForFunction(()=>document.querySelector('[data-testid="remaining-count"]')?.textContent?.trim().match(/^[2۲٢]$/));
  assert.equal(await readNumber("planned-count"),2);
  assert.equal(await readNumber("existing-count"),0);
  const generate = page.getByTestId("generate-sessions");
  const responsePromise = page.waitForResponse(r=>r.url().includes("/auth/bff/Occurrences/generate") && r.request().method()==="POST");
  await generate.click();
  const response = await responsePromise;
  const sent = response.request().postDataJSON();
  assert.equal(sent.classId,cls.id);
  assert.match(sent.fromDateUtc,/^\d{4}-\d{2}-\d{2}$/);
  assert.ok(response.ok());
  const generated = (await response.json()).data;
  assert.equal(generated.createdCount,2);
  assert.equal(generated.remainingSessionCount,0);
  await page.getByTestId("generation-result").waitFor();
  await page.waitForFunction(()=>document.querySelector('[data-testid="remaining-count"]')?.textContent?.trim().match(/^[0۰٠]$/));
  assert.equal(await readNumber("existing-count"),2);
  assert.ok(await generate.isDisabled());
  const persisted = await api("/Occurrences/planning-summary?classId="+cls.id,"GET",undefined,token);
  assert.equal(persisted.nonCancelledSessionCount,2);
  assert.equal(persisted.remainingSessionCount,0);
  const rows = await api("/Occurrences?classId="+cls.id,"GET",undefined,token);
  assert.equal(rows.length,2);
  assert.ok(rows.every(o=>Date.parse(o.endsAtUtc)-Date.parse(o.startsAtUtc)===90*60000));
  const overflow=await page.evaluate(()=>document.documentElement.scrollWidth-document.documentElement.clientWidth);
  assert.ok(overflow<=1,"mobile horizontal overflow: "+overflow);
  console.log("PC02D_BROWSER_REAL_API_COMPLETE: mobile UI -> BFF -> ASP.NET -> PostgreSQL, cap and duration");
} finally { await browser.close(); }
