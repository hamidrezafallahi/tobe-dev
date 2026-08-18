/**
 * Keep in sync with FrontEnd/lib/classroomModerator.ts
 * Run: node scripts/classroom-moderator-unit.mjs
 */
function sameId(a, b) {
  const left = Number(a);
  const right = Number(b);
  return Number.isFinite(left) && Number.isFinite(right) && left > 0 && left === right;
}

function isClassroomModerator(opts) {
  if (opts.roomState?.awaitingAdmission) return false;
  if (opts.roomState?.selfIsTeacher) return true;
  if (sameId(opts.roomState?.selfUserId, opts.roomState?.teacherUserId)) return true;
  if (sameId(opts.userId, opts.roomState?.teacherUserId)) return true;
  return (
    opts.role === "Teacher" ||
    opts.role === "Director" ||
    opts.role === "Developer"
  );
}

function assert(cond, msg) {
  if (!cond) throw new Error(msg);
}

assert(isClassroomModerator({ role: "Teacher" }), "Teacher role must see the panel");
assert(isClassroomModerator({ role: "Director" }), "Director role must see the panel");
assert(!isClassroomModerator({ role: "Student" }), "Student role must not see the panel");
assert(
  !isClassroomModerator({
    role: "Teacher",
    roomState: { awaitingAdmission: true },
  }),
  "Waiting participants must not moderate"
);
assert(
  isClassroomModerator({
    role: "Student",
    roomState: { selfIsTeacher: true, teacherUserId: 9, selfUserId: 9 },
  }),
  "Hub selfIsTeacher must win"
);
assert(
  isClassroomModerator({
    role: "Student",
    userId: "4",
    roomState: { teacherUserId: 4, selfUserId: 99 },
  }),
  "Matching Redux user id must moderate"
);
assert(
  isClassroomModerator({
    role: "Student",
    userId: "1",
    roomState: { teacherUserId: 8, selfUserId: 8 },
  }),
  "Matching hub self/teacher ids must moderate"
);
assert(
  !isClassroomModerator({
    role: "Student",
    userId: "3",
    roomState: { teacherUserId: 8, selfUserId: 3, selfIsTeacher: false },
  }),
  "Student ids must not moderate"
);

console.log("MODERATOR_UNIT_OK");
