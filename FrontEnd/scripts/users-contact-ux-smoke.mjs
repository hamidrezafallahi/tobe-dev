import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import ts from "typescript";

const page = readFileSync(new URL("../app/dashboard/users/page.tsx", import.meta.url), "utf8");
const dict = readFileSync(new URL("../lib/i18n/dict/identity.ts", import.meta.url), "utf8");
const ast = ts.createSourceFile("page.tsx", page, ts.ScriptTarget.Latest, true, ts.ScriptKind.TSX);
assert.equal(ast.parseDiagnostics.length, 0, "Users page must parse as TSX");
const table = page.slice(page.indexOf("<DataTable"), page.indexOf("</DataTable>") >= 0 ? page.indexOf("</DataTable>") : page.indexOf("{status===\"deleted\" && deletedData"));
assert.ok(table.includes('t("usersAdmin.edit")'));
assert.ok(!table.includes('openSensitive(u,"identity")'));
assert.ok(!table.includes('identityAdmin.change'));
assert.ok(page.includes('openContact("email")'));
assert.ok(page.includes('openContact("phone")'));
assert.ok(page.includes('open={form !== null && sensitive === null}'));
assert.ok(page.includes('!canChangeContact || editDirty || busy || secretBusy'));
assert.ok(page.includes('canAssignRole(myRole, editingUser.role)'));
assert.ok(page.includes('setForm(null);\n        setContactSent(true);'));
assert.ok(page.includes('Identity/changes/users/${sensitive.user.id}'));
assert.ok(page.includes('{kind,value:kind==="phone"?phone:value,currentPassword}'));
assert.ok(page.includes('if (contactSent) return;'));
assert.ok(page.includes('role="status"'));
assert.ok(page.includes('role="alert"'));
const save = page.slice(page.indexOf("const body = form.id"), page.indexOf("const r=await identityRequest(form.id"));
const existing = save.slice(0, save.indexOf(": { fullName"));
assert.ok(!/email:|phone:|newPassword:/.test(existing), "Normal profile PUT must not write credentials");
assert.ok(page.includes('{!form.id && <label className="fld">'), "Initial password is create-only");
assert.ok(page.includes('openPasswordReset'));
assert.ok(page.includes('Number(me?.id) !== editingUser.id && canAssignRole(myRole, editingUser.role)'));
assert.ok(page.includes('!canResetPassword || editDirty || busy || secretBusy'));
assert.ok(page.includes('open={sensitive?.type === "password"}'));
assert.ok(page.includes('open={sensitive!==null && sensitive.type !== "password"}'));
assert.ok(page.includes('locale, { newPassword: resetPassword }, "PUT"'));
assert.ok(page.includes('setPasswordResetDone(true)'));
assert.ok(page.includes('setResetPassword("");setPasswordResetDone(false);'));
for (const key of ["editEmail", "editPhone", "addPhone", "sendCodes", "saveProfileFirst", "requestSentBody", "waitForConfirmation", "sameContact", "resetPassword", "resetPasswordWarning", "resetPasswordDone", "resetPasswordHandoff"]) {
  assert.equal(dict.split('"' + key + '":').length, 3, key + " must exist in both locales");
}
console.log("USERS_CONTACT_UX_SOURCE_OK");
