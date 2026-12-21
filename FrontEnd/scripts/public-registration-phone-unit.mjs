import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { publicContactPhoneForApi } from "../lib/fa.ts";
for (const [raw, expected] of [
  ["+1 (202) 555-0123", "+1 (202) 555-0123"],
  ["۰۰۳۷۴ ۷۷ ۱۲۳۴۵۶", "00374 77 123456"],
  ["+49 151 23456789", "+49 151 23456789"],
  ["۰۹۱۲ ۱۲۳ ۴۵۶۷", "09121234567"],
  ["۹۱۲۱۲۳۴۵۶۷", "+989121234567"],
  ["989121234567", "+989121234567"],
  ["12345", null], ["", null], ["+12abc", null], ["+012345", null], ["+1234567890123456", null]
]) assert.equal(publicContactPhoneForApi(raw), expected);
for (const path of ["../app/placement-request/PlacementRequestClient.tsx","../app/contact/ContactClient.tsx"]) {
  const page = readFileSync(new URL(path, import.meta.url), "utf8");
  assert.ok(page.includes("publicContactPhoneForApi"));
  assert.ok(!page.includes("normalizeIranMobile"));
}
const register=readFileSync(new URL("../components/site/RegisterForm.tsx",import.meta.url),"utf8");
assert.ok(register.includes('method="post"'));
assert.ok(register.includes('phone: rawPhone, phoneCountryCode'));
assert.ok(register.includes('PhoneCountrySelect'));
assert.ok(!register.includes('normalizeIranMobile'));
assert.ok(register.includes('fetch("/auth/register"'));
const auth=readFileSync(new URL("../lib/server/passwordAuth.ts",import.meta.url),"utf8");
assert.ok(auth.includes("res.cookies.set(ACCESS_COOKIE"));
assert.ok(auth.includes('endpoint === "register"'));
const loginForm=readFileSync(new URL("../components/site/LoginForm.tsx",import.meta.url),"utf8");
const registerPage=readFileSync(new URL("../app/register/page.tsx",import.meta.url),"utf8");
assert.ok(loginForm.includes('"/register?next=%2Fdashboard%2Fplacement" : "/register"'));
assert.ok(register.includes('placementAfterRegistration ? "/dashboard/placement" : "/dashboard"'));
assert.doesNotMatch(loginForm, /registrationEnabled/);
assert.ok(registerPage.includes('return <RegisterForm placementAfterRegistration={next === "/dashboard/placement"} />'));
const placementPage=readFileSync(new URL("../app/placement-request/page.tsx",import.meta.url),"utf8");
assert.ok(placementPage.includes('href="/dashboard/placement"'));
assert.ok(placementPage.includes('href="/register?next=%2Fdashboard%2Fplacement"'));
assert.ok(placementPage.includes('<PlacementRequestClient'));
assert.doesNotMatch(registerPage, /publicRegistrationEnabled/);
console.log("PUBLIC_REGISTRATION_PHONE_UNIT_OK");
