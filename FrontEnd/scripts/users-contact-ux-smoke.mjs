import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import ts from "typescript";

const page = readFileSync(new URL("../app/dashboard/users/page.tsx", import.meta.url), "utf8");
const shell = readFileSync(new URL("../components/shell/DashShell.tsx", import.meta.url), "utf8");
const password = readFileSync(new URL("../app/account/password/page.tsx", import.meta.url), "utf8");
const ast = ts.createSourceFile("page.tsx", page, ts.ScriptTarget.Latest, true, ts.ScriptKind.TSX);
assert.equal(ast.parseDiagnostics.length, 0, "Users page must parse as TSX");
for (const removed of ["openContact", "openPasswordReset", "Identity/changes", "sendCodes", "contactSent", "reset-user-password"])
  assert.ok(!page.includes(removed), removed + " must not exist in administrative editing");
assert.ok(page.includes('email:form.email.trim()'));
assert.ok(page.includes('phoneChanged ? { phone }'));
assert.ok(page.includes('newPassword:form.password'));
assert.ok(page.includes('required={!form.id}'));
assert.ok(page.includes('canAssignRole(myRole, editingUser.role)'));
assert.ok(page.includes('>#{u.id}</bdi>'));
assert.ok(shell.includes('>#{user.id}</bdi>'));
assert.ok(!password.includes('IdentityConfirmation'));
assert.ok(page.includes('Users/lifecycle/${sensitive.user.id}/hard-delete'));
console.log("USERS_CONTACT_UX_SOURCE_OK");
