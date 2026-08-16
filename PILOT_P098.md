# PILOT P098 — پایلوت ۳ کلاس end-to-end (۹ قدم PRODUCT §8)

> **فاز:** P098  
> **Pri:** P0 · **Dep:** P084 + P068 + P052  
> **DoD:** گزارش پایلوت  
> **Out of scope:** ادعای عمومی Gate F، Parent (P091)، SFU  
> **P099:** فریز + Sev کد در `FREEZE_P099.md` (automated 2026-08-16)  
> **P100:** چک‌لیست `GATE_F.md` — `P100_PUBLIC_CLAIM_WITHHELD` تا تیک جدول میدانی  
> **امضای automated:** 2026-08-16

## نتیجهٔ کد (این فاز)

مسیر ۹ قدمی PRODUCT §8 برای **۳ کلاس** در TestServer سبز است. این **پروکسی داخلی** است، نه سه کلاس زنده روی staging.

| قدم | PRODUCT §8 | وضعیت automated | شواهد |
|-----|------------|-----------------|--------|
| 1 | Staff کاربر می‌سازد | Done | `POST /api/Users` نقش Student ×۳ |
| 2 | Placement سطح را پیشنهاد می‌دهد | Done | `POST /api/Placement/{id}/attempts` → `recommendedLevel` |
| 3 | Term + Class + enroll + Invoice | Done | یک ترم پایلوت؛ ۳ کلاس؛ Invoice Issued |
| 4 | پرداخت ثبت می‌شود | Done | Cash تا Paid |
| 5 | دانش‌آموز تقویم و مواد را می‌بیند | Done | `Occurrences/mine` + `Modules/learning-path` |
| 6 | معلم Session را شروع می‌کند؛ Join | Done | hub `JoinRoom` معلم+دانش‌آموز (نه AV میدانی) |
| 7 | حضور ثبت می‌شود | Done | `PUT /api/Attendance` Present روی occurrenceها |
| 8 | تکلیف داده / تحویل / نمره | Done | Assignment submit + grade |
| 9 | Certificate + گزارش مدیر | Done | گواهی Attendance + `GET /api/DirectorDashboard` |

## گزارش پایلوت (automated — 2026-08-16)

| متریک | مقدار |
|--------|--------|
| کلاس‌های کامل‌شده (۹ قدم) | **3 / 3** |
| محیط | In-memory / TestServer (`InstituteApiFactory`) |
| AV واقعی پشت NAT دو شبکه | **Out — ops** (`TURN.md` / `GATE_E.md`) |
| سه کلاس زندهٔ آموزشگاه | **Out — تیک جدول میدانی زیر** |

> خروجی ماشین‌خوان: خط `P098_PILOT_REPORT` در لاگ `PilotP098Tests`.

## چک‌لیست میدانی (staging — امضای ops)

سه کلاس واقعی، بدون اکسل. تا تیک نخورند، **ادعای عمومی Gate F withheld** است (`GATE_F.md`).

| # | کلاس | ۹ قدم بدون اکسل | Join AV واقعی | Sev-1 باز | امضا / تاریخ |
|---|------|------------------|---------------|-----------|--------------|
| 1 | | ☐ | ☐ | ☐ | |
| 2 | | ☐ | ☐ | ☐ | |
| 3 | | ☐ | ☐ | ☐ | |

## مرز با فازهای بعد

| P098 | P099 | P100 |
|------|------|------|
| گزارش پایلوت + پروکسی ۳ کلاس | فقط bugfix Sev-1/Sev-2 پایلوت + فریز فیچر | چک‌لیست Gate F؛ **ادعای عمومی withheld** تا پایلوت واقعی |

## فرمان‌های تأیید سریع

```powershell
# از ریشهٔ ریپو
./scripts/pilot-p098-verify.ps1

dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter PilotP098Tests
```
