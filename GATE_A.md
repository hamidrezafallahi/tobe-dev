# Gate A — Stabilize current core (W0)

> **تاریخ:** 2026-08-13  
> **محدوده:** P001–P012 + P009b (TURN مینیمال)  
> **فرض:** آموزشگاه کوچک / تک‌tenant / سقف ۱۰ نفر / بدون SFU

## نتیجهٔ کد (این امضا)

| معیار | وضعیت |
|--------|--------|
| AuthZ: Student به `/api/Users` نرسد | Done — تست `P002_Student_cannot_access_users_admin` |
| Unique enrollment `(ClassId, StudentUserId)` | Done — ایندکس unique + تست 409 |
| ظرفیت؛ نفر ۱۱ رد | Done — تست `P004_Eleventh_student_is_rejected` |
| Join فقط معلم کلاس / enrolled / Director؛ Staff AV خیر | Done — تست‌های P005 |
| بعد از Close، join/chat رد | Done — تست P006 |
| Preflight mic/cam با پیام FA/EN | Done — `ClassroomPreflight` |
| لاگ ساختاریافته join/leave/signal | Done — `ClassroomHub` با `SessionId`/`UserId`/`ConnectionId` |
| داشبورد بدون دادهٔ فیک | Done — `GET /api/Classes/mine` |
| Seed ضعیف در Production بدون rotate | Done — `ShouldRefuseUserSeed` + `MustChangePassword` |
| TURN مینیمال در compose | Done — سرویس `coturn` + `GET /api/LiveSessions/ice-servers` |
| Build BE + FE | باید سبز باشد (حلقهٔ بیلد همین تاریخ) |
| ۵ کاربر همزمان پشت NAT روی staging | **Ops — امضای میدانی** (کد آماده است؛ اجرای زنده با تیم) |

## امضای میدانی (Staging — مسئول اجرا)

بدون این ردیف، Gate A برای پایلوت واقعی کامل نیست. کد بلاک‌کنندهٔ W0 بسته شده است.

- [ ] `docker compose -f docker-compose.dev.yml up -d --build`
- [ ] `TURN_EXTERNAL_IP` = IP عمومی staging (نه `127.0.0.1`)
- [ ] پنج کاربر از حداقل دو شبکه (یکی پشت NAT) Join موفق
- [ ] در لاگ backend: `Classroom join` / `Classroom leave` دیده می‌شود
  ```bash
  docker logs institute-backend-dev 2>&1 | findstr Classroom
  ```
- [ ] رمز seed عوض شده (`/account/password`)؛ `ChangeMe!123` در prod استفاده نشود
- [ ] Sev-1 classroom باز نباشد

## نحوهٔ tail لاگ classroom (P008)

جستجو کنید: `Classroom join` ، `Classroom leave` ، `Classroom signal error` ، `Classroom disconnect`.

PII اضافه‌ای لاگ نمی‌شود (نام کامل در این رویدادها نیست؛ فقط شناسهٔ عددی کاربر/جلسه/اتصال).
