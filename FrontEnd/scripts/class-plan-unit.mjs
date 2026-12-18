import assert from "node:assert/strict";
import {classPlanPayload,requiresClassPlan} from "../lib/classPlan.ts";
const form={courseId:"7",plannedSessionCount:"24",sessionDurationMinutes:"90",syllabusSummary:" Unit 1 "};
assert.equal(requiresClassPlan(form),true);
assert.equal(requiresClassPlan({...form,id:8}),true);
assert.deepEqual(classPlanPayload(form),{courseId:7,plannedSessionCount:24,sessionDurationMinutes:90,syllabusSummary:"Unit 1"});
console.log("COURSE_CLASS_FORM_CONTRACT_COMPLETE");