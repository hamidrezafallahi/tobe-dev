import assert from "node:assert/strict";
import { isIranianNationalCode, isForeignUsername, normalizeLoginName } from "../lib/loginName.ts";
for (const value of ["0123456789", "۰۱۲۳۴۵۶۷۸۹", "٠١٢٣٤٥٦٧٨٩"])
  assert.equal(isIranianNationalCode(value), true);
for (const value of ["", "1111111111", "0123456780", "123456789", "01234567890", "0123a56789"])
  assert.equal(isIranianNationalCode(value), false);
assert.equal(normalizeLoginName(" ۰۱۲۳۴۵۶۷۸۹ "), "0123456789");
assert.equal(isForeignUsername("Student.123"), true);
assert.equal(isForeignUsername("0123456789"), false);
assert.equal(isForeignUsername("a@b.com"), false);
console.log("LOGIN_NAME_UNIT_OK");
