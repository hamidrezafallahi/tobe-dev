import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { userPhoneForApi, userPhoneInput } from "../lib/fa.ts";

for (const [raw, expected] of [
  ["9121234567", "+989121234567"],
  ["۹۱۲۱۲۳۴۵۶۷", "+989121234567"],
  ["09121234567", "09121234567"],
  ["+989121234567", "+989121234567"],
  ["+374 77 123456", "+374 77 123456"],
  ["+1 (202) 555-0123", "+1 (202) 555-0123"],
  ["۰۰۴۹ ۱۵۱ ۲۳۴۵۶۷۸۹", "0049 151 23456789"],
  [" +۴۴ ۷۹۱۱ ۱۲۳۴۵۶ ", "+44 7911 123456"],
  ["", null],
  ["   ", null],
  ["invalid", "invalid"], // server rejects invalid numbers; never silently replace with null
]) assert.equal(userPhoneForApi(raw), expected);
assert.equal(userPhoneInput("+۳۷۴ ۷۷ "), "+374 77 ");
const page = readFileSync(new URL("../app/dashboard/users/page.tsx", import.meta.url), "utf8");
assert.ok(!page.includes("iranMobileInput"));
assert.ok(!page.includes('pattern={form.id'));
assert.ok(page.includes('autoComplete="tel"'));
console.log("USERS_INTERNATIONAL_PHONE_UNIT_OK");
