import assert from "node:assert/strict";
import { iranMobileForApi, iranMobileInput, isIranMobile } from "../lib/fa.ts";

for (const raw of ["9121234567", "۹۱۲۱۲۳۴۵۶۷", "٩١٢١٢٣٤٥٦٧", "09121234567", "+989121234567", " +۹۸۹۱۲۱۲۳۴۵۶۷ "]) {
  const local = iranMobileInput(raw);
  assert.equal(local, "9121234567");
  assert.equal(isIranMobile(local), true);
  assert.equal(iranMobileForApi(local), "+989121234567");
}
for (const raw of ["", "912", "8121234567", "91212345670", "912123456x", "+449121234567", "0912123456", "912 1234567"]) {
  const local = iranMobileInput(raw);
  assert.equal(isIranMobile(local), false);
  assert.equal(iranMobileForApi(local), null);
}
assert.equal(iranMobileForApi("+989121234567"), null);
assert.equal(iranMobileInput(""), "");
console.log("USERS_MOBILE_UNIT_OK");
