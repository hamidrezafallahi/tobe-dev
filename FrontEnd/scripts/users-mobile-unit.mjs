import assert from "node:assert/strict";
import { iranMobileForApi, iranMobileInput, isIranMobile } from "../lib/fa.ts";

for (const raw of ["9121720295", "۹۱۲۱۷۲۰۲۹۵", "٩١٢١٧٢٠٢٩٥", "09121720295", "+989121720295", " +۹۸۹۱۲۱۷۲۰۲۹۵ "]) {
  const local = iranMobileInput(raw);
  assert.equal(local, "9121720295");
  assert.equal(isIranMobile(local), true);
  assert.equal(iranMobileForApi(local), "+989121720295");
}
for (const raw of ["", "912", "8121720295", "91217202950", "912172029x", "+449121720295", "0912172029", "912 1720295"]) {
  const local = iranMobileInput(raw);
  assert.equal(isIranMobile(local), false);
  assert.equal(iranMobileForApi(local), null);
}
assert.equal(iranMobileForApi("+989121720295"), null);
assert.equal(iranMobileInput(""), "");
console.log("USERS_MOBILE_UNIT_OK");
