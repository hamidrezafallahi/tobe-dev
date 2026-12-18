import assert from "node:assert/strict";
import {parsePublicClassId,catalogClassHref} from "../lib/coursePublic.ts";
for(const value of ["0","-1","1.5","1e3","2147483648","01",["1","2"],undefined]) assert.equal(parsePublicClassId(value),null);
assert.equal(parsePublicClassId("123"),123);
assert.equal(catalogClassHref({classId:4,courseId:7,seatsLeft:1}),"/courses/7#class-4");
assert.equal(catalogClassHref({classId:4,seatsLeft:1}),undefined);
console.log("PUBLIC_COURSE_CONTRACT_COMPLETE");