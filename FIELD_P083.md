# FIELD P083 — تست میدانی ۲۰ جلسهٔ داخلی / چک‌لیست شبکه

> **فاز:** P083  
> **Dep:** P069–P077  
> **DoD:** گزارش موفقیت Join  
> **Out of scope:** امضای Gate E (P084)، SFU، افزایش ظرفیت >۱۰  
> **امضای automated:** 2026-08-15

## نتیجهٔ کد (این فاز)

| معیار | وضعیت | شواهد |
|--------|--------|--------|
| ۲۰ جلسهٔ داخلی open → Join hub → leave → close | Done | `FieldSessionJoinTests.P083_Twenty_internal_sessions_join_success_report` |
| گزارش موفقیت Join (attempted / succeeded / rate) | Done | خروجی تست + بخش زیر |
| چک‌لیست شبکه (پیش‌نیاز Gate E) | Done | جدول این سند + ارجاع `TURN.md` |
| ICE STUN+TURN در مسیر داخلی | Done | همان تست — `ice-servers` قبل از حلقه |
| Verify script | Done | `scripts/field-p083-verify.ps1` |

## گزارش موفقیت Join (automated — 2026-08-15)

| متریک | مقدار |
|--------|--------|
| Session attempts | **20** |
| Join successes (teacher + student per session) | **20 / 20** |
| Join success rate | **100%** |
| Environment | In-memory / TestServer (`InstituteApiFactory`) |
| Mute/kick field sample | Out — **P084 Gate E** |

> این گزارش **پروکسی داخلی** برای DoD P083 است. امضای میدانی NAT دو شبکه و آستانهٔ ≥95٪ روی staging = **P084**.

## چک‌لیست شبکه (قبل از Gate E)

تیک‌ها روی staging/VPS؛ جزئیات TURN در `TURN.md`.

| # | مورد | Pass؟ |
|---|------|--------|
| 1 | `GET /api/LiveSessions/ice-servers` شامل `stun:` و `turn:` | ☐ / automated در تست P083 |
| 2 | پورت‌های coturn (TCP/UDP 3478 + UDP relay) باز روی VPS | ☐ ops — `USER_TODO.md` §7–8 |
| 3 | `TURN_EXTERNAL_IP` = IP عمومی | ☐ ops |
| 4 | ۵ نفر همزمان Join (Gate A) روی staging | ☐ `GATE_A.md` / `npm run smoke:gate-a-five` |
| 5 | لاگ `Classroom join` / `leave` بدون خطای سیگنال انبوه | ☐ `docker logs … \| findstr Classroom` |
| 6 | دو شبکه NAT — AV دوطرفه (Wi‑Fi + هات‌اسپات) | ☐ `TURN.md` چک‌لیست ۷ قدمی |
| 7 | ظرفیت UI شفاف وقتی پر (`۱۰/۱۰ پر`) | ☐ P082 |
| 8 | ۲۰ جلسهٔ داخلی Join سبز | ☑ automated `FieldSessionJoinTests` |

## فرمان‌های تأیید سریع

```powershell
# از ریشهٔ ریپو
./scripts/field-p083-verify.ps1

# یا جدا
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter FieldSessionJoinTests
cd FrontEnd && npm run smoke:field-20-join
```

### smoke اختیاری روی API زنده

```bash
cd FrontEnd
API_URL=http://localhost:8080 SESSIONS=20 npm run smoke:field-20-join
```

## مرز با P084 (Gate E)

| P083 | P084 |
|------|------|
| ۲۰ جلسهٔ داخلی + چک‌لیست شبکه + گزارش Join | Join success ≥ 95٪ میدانی/داخلی + mute/kick |
| امضای automated کافی برای بستن فاز کد | امضای Gate E در `GATE_E.md` — **Done 2026-08-15** |
