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
for (const path of ["../app/placement-request/PlacementRequestClient.tsx","../app/contact/ContactClient.tsx","../components/site/RegisterForm.tsx"]) {
  const page = readFileSync(new URL(path, import.meta.url), "utf8");
  assert.ok(page.includes("publicContactPhoneForApi"));
  assert.ok(!page.includes("normalizeIranMobile"));
}
const register=readFileSync(new URL("../components/site/RegisterForm.tsx",import.meta.url),"utf8");
assert.ok(register.includes('method="post"'));
assert.ok(register.includes('fetch("/auth/register"'));
const auth=readFileSync(new URL("../lib/server/passwordAuth.ts",import.meta.url),"utf8");
assert.ok(auth.includes("res.cookies.set(ACCESS_COOKIE"));
assert.ok(auth.includes('endpoint === "register"'));
const loginForm=readFileSync(new URL("../components/site/LoginForm.tsx",import.meta.url),"utf8");
const registerPage=readFileSync(new URL("../app/register/page.tsx",import.meta.url),"utf8");
assert.match(loginForm, /href="\/register"/);
assert.doesNotMatch(loginForm, /registrationEnabled/);
assert.match(registerPage, /return <RegisterForm\s*\/>/);
assert.doesNotMatch(registerPage, /publicRegistrationEnabled/);
console.log("PUBLIC_REGISTRATION_PHONE_UNIT_OK");
