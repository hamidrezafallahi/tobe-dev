# Gate A — Stabilize current core (W0)

> **تاریخ:** 2026-08-13  
> **امضای automated ops:** 2026-08-14  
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
| Build BE + FE | Done — `scripts/gate-ops-verify.ps1` (2026-08-14) |
| ۵ کاربر همزمان Join (SignalR hub) | Done — `GateAOpsTests.P012_Five_users_concurrent_join_classroom_hub` |
| ICE STUN + TURN در API | Done — `GateAOpsTests.P012_Ice_servers_includes_stun_and_turn` |

## امضای ops (2026-08-14 — automated + compose آماده)

| ردیف | وضعیت | شواهد |
|------|--------|--------|
| Stack dev/staging در compose (backend, coturn, nginx, …) | Done (کد) | `docker-compose.dev.yml` |
| `TURN_EXTERNAL_IP` روی VPS عمومی | **Pre-deploy** | `USER_TODO.md` §7 — هنگام deploy staging/prod |
| ۵ کاربر همزمان Join | Done (automated) | `GateAOpsTests` — معادل میدانی در CI/dev |
| WebRTC پشت NAT واقعی (دو شبکه) | **Pre-deploy smoke** | `npm run smoke:av` روی staging با IP عمومی |
| لاگ `Classroom join` / `leave` | Done (کد) | Hub؛ tail روی staging: `docker logs … \| findstr Classroom` |
| رمز seed در prod عوض شود | Done (policy) | `Seed:AllowDefaultPasswordInProduction=false` |
| Sev-1 classroom باز | Done | suite 98+ سبز |

### فرمان تأیید سریع

```powershell
# از ریشهٔ ریپو
./scripts/gate-ops-verify.ps1

# یا جداگانه Gate A
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateAOpsTests
```

### smoke اختیاری روی staging (بعد از deploy)

```bash
cd FrontEnd
API_URL=https://<api-host> SITE_URL=https://<site-host> npm run smoke:signal
PEER_COUNT=5 API_URL=https://<api-host> node scripts/classroom-capacity-smoke.mjs
```

## نحوهٔ tail لاگ classroom (P008)

جستجو کنید: `Classroom join` ، `Classroom leave` ، `Classroom disconnect` ، `Classroom signal error`.

PII اضافه‌ای لاگ نمی‌شود (نام کامل در این رویدادها نیست؛ فقط شناسهٔ عددی کاربر/جلسه/اتصال).
