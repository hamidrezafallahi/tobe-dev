import assert from "node:assert/strict";
import { matchesEnrollmentStudent, submitEnrollmentSelection } from "../lib/enrollmentSelection.ts";

const ali = { id: 123, fullName: "علی رضایی", email: "Ali@example.com", phone: "+989121234567", role: "Student" };
for (const q of ["علي رضایی", "ALI@EXAMPLE", "۱۲۳", "٠٩١٢١٢٣٤٥٦٧", "+98 912 123 4567", "0912", "912123"]) assert.equal(matchesEnrollmentStudent(ali, q), true, q);
assert.equal(matchesEnrollmentStudent(ali, "unrelated"), false);
assert.equal(matchesEnrollmentStudent({ ...ali, role: "Teacher" }, ""), false);
assert.equal(matchesEnrollmentStudent({ ...ali, phone: null }, "999"), false);
const calls = [];
const sara = { ...ali, id: 456 };
const third = { ...ali, id: 789 };
const result = await submitEnrollmentSelection([ali, sara, ali, third], async (student) => {
  calls.push(student.id);
  if (student.id === 456) return { ok: false, error: "capacity" };
  if (student.id === 789) throw new Error("network");
  return { ok: true };
});
assert.deepEqual(calls, [123, 456, 789]);
assert.deepEqual(result.succeeded.map(s => s.id), [123]);
assert.deepEqual(result.failed.map(s => s.student.id), [456, 789]);
assert.equal(result.failed[0].error, "capacity");
console.log("ENROLLMENT_SELECTION_UNIT_OK");
