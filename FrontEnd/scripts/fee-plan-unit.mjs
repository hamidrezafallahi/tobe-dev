import assert from "node:assert/strict";
import { feePayload, newFeeForm, editFeeForm, matchingFee, parseFeeAmount, feeFormFromQuery } from "../lib/feePlanForm.ts";
const p = {...newFeeForm("program","7"), title:" Tuition ", amount:"۱٬۲۰۰٬۰۰۰٫۵۰"};
assert.deepEqual(feePayload(p),{programId:7,termId:null,title:"Tuition",amount:1200000.5,currency:"IRR"});
assert.deepEqual(feePayload({...p,termId:"4",classId:"8",courseId:"9"}),{programId:7,termId:4,title:"Tuition",amount:1200000.5,currency:"IRR"});
assert.deepEqual(feePayload({...p,scope:"class",classId:"8",termId:"4"}),{classId:8,title:"Tuition",amount:1200000.5,currency:"IRR"});
assert.equal(feePayload({...p,scope:"course",courseId:"9",termId:"4"}),null);
for(const invalid of ["","-1200","+1200","12x","1,23","1.234","1e4","NaN","1 200","9999999999999999","90071992547409.91"]) assert.equal(parseFeeAmount(invalid),null,invalid);
assert.equal(parseFeeAmount("۰"),0);
assert.equal(parseFeeAmount("١٢٣٫٤٥"),123.45);
assert.equal(feePayload({...p,termId:"0"}),null);
assert.equal(feePayload({...p,programId:"0"}),null);
assert.equal(feePayload({...p,title:"  "}),null);
const plans=[{id:1,scope:"Program",programId:7,title:"Default",amount:1.25,currency:"IRR"},{id:2,scope:"Program",programId:7,termId:4,title:"Term",amount:2,currency:"IRR"},{id:3,scope:"Class",classId:8,termId:4,title:"Class",amount:3,currency:"IRR"},{id:4,scope:"Course",courseId:9,termId:4,title:"Legacy",amount:4,currency:"IRR"}];
assert.equal(matchingFee(p,plans).id,1);
assert.equal(matchingFee({...p,termId:"4"},plans).id,2);
assert.equal(matchingFee(editFeeForm(plans[2]),plans).id,3);
assert.equal(editFeeForm(plans[3]),null);
assert.equal(feePayload(editFeeForm(plans[0])).amount,1.25);
assert.equal(feeFormFromQuery("?programId=7").programId,"7");
assert.equal(feeFormFromQuery("?classId=8").scope,"class");
assert.equal(feeFormFromQuery("?courseId=9"),null);
assert.equal(feeFormFromQuery("?programId=7&classId=8"),null);
assert.equal(feeFormFromQuery("?programId=-1"),null);
console.log("PC03B_FEE_FORM_CONTRACT_COMPLETE");

// Archived course provenance is never an editable fee scope.
assert.equal(editFeeForm({id:99,scope:"ArchivedCourse",archivedCourseId:7,title:"Archived",amount:100,currency:"IRR"}),null);
