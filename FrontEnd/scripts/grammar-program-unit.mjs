import assert from "node:assert/strict";
import {grammarCoursePayload} from "../lib/grammarCourseForm.ts";
const blank={relatedCourseId:"",originalCourseId:""};
assert.deepEqual(grammarCoursePayload(blank),{});
assert.deepEqual(grammarCoursePayload({...blank,relatedCourseId:"7"}),{relatedCourseId:7});
assert.deepEqual(grammarCoursePayload({...blank,originalCourseId:"7"}),{relatedCourseId:0});
for(const value of ["0","-1","1.5","01","2147483648","1e3"]) assert.equal(grammarCoursePayload({...blank,relatedCourseId:value}),null);
console.log("GRAMMAR_COURSE_CONTRACT_COMPLETE");