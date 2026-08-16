# Gate F — Public Ready (W5)

> **فاز:** P100  
> **Pri:** P0 · **Dep:** P099  
> **DoD:** چک‌لیست ۹ قدمی سبز  
> **تاریخ چک‌لیست کد:** 2026-08-16  
> **فرض:** آموزشگاه کوچک / تک‌tenant / سقف ۱۰ / **بدون SFU**  
> **Out of scope:** Parent (P091)، بستن P079، فیچر جدید، SFU

## حکم (رک)

چک‌لیست **کد** مسیر ۹ قدمی PRODUCT §8 برای ۳ کلاس در TestServer سبز است.  
جدول میدانی `PILOT_P098.md` هنوز ☐ است.

**ادعای «سایت آموزشگاهی کامل» مجاز نیست.**

`P100_PUBLIC_CLAIM_WITHHELD`

PRODUCT §13: Gate F→Public claim فقط وقتی مسیر ۹ قدمی روی **پایلوت واقعی** سبز باشد.

## چک‌لیست ROADMAP §8

| معیار Gate F | وضعیت کد | وضعیت میدانی | شواهد |
|--------------|----------|--------------|--------|
| مسیر ۹ قدمی PRODUCT §8 روی ≥۳ کلاس | **Done (TestServer ×۳)** | **باز — ☐** | `PilotP098Tests` · جدول `PILOT_P098.md` |
| Audit | Done | Pre-deploy | `AuditLogTests` · `/dashboard/audit` |
| Certificate | Done | Pre-deploy | `AttendanceCertificateTests` · `/verify` |
| Backup restore | Done (drill اسکریپت) | Staging copy ☐ | `BackupRestoreTests` · `BACKUP.md` |
| Sev-1 = 0 | **Sev-1 کد = 0** | کلاس زنده ☐ | `FREEZE_P099.md` · سوئیت |

تیک‌های ROADMAP §8 Gate F **عمداً خالی می‌مانند** تا ops سه کلاس زنده را امضا کند.

## مسیر ۹ قدمی (automated — 2026-08-16)

همان جدول P098؛ رگرسیون تحت فریز P099.

| قدم | PRODUCT §8 | TestServer |
|-----|------------|------------|
| 1 | Staff کاربر می‌سازد | Done |
| 2 | Placement سطح را پیشنهاد می‌دهد | Done |
| 3 | Term + Class + enroll + Invoice | Done |
| 4 | پرداخت ثبت می‌شود | Done |
| 5 | دانش‌آموز تقویم و مواد را می‌بیند | Done |
| 6 | معلم Session را شروع می‌کند؛ Join | Done (hub، نه AV NAT) |
| 7 | حضور ثبت می‌شود | Done |
| 8 | تکلیف داده / تحویل / نمره | Done |
| 9 | Certificate + گزارش مدیر | Done |

## آنچه این فاز نیست

| مورد | وضعیت |
|------|--------|
| ادعای عمومی / بازاریابی «سایت کامل» | **Withheld** |
| سه کلاس زنده بدون اکسل | ops — `PILOT_P098.md` |
| AV پشت NAT دو شبکه | ops — `TURN.md` |
| P091 Parent | Out |
| بستن ردیف ROADMAP P079 | Out |

## فرمان‌های تأیید سریع

```powershell
./scripts/gate-f-verify.ps1

dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateFTests
```

شواهد تست: `GateFTests` — چک‌لیست + withheld claim + جدول میدانی ☐ + شواهد Audit/Certificate/Backup.
