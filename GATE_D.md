# Gate D — Billing pilot (W3)

> **تاریخ:** 2026-08-15  
> **امضای ops:** 2026-08-15 (automated)  
> **محدوده:** P053–P068 (FeePlan، Invoice/Payment، بدهکاران، Receipt، گزارش ترم)  
> **هدف:** یک **ترم پایلوت** با وصول دستی کامل  
> **فرض:** آموزشگاه کوچک / تک‌tenant / بدون PSP واقعی / بدون SFU

## نتیجهٔ کد (این امضا)

| معیار Gate D (ROADMAP §8) | وضعیت | شواهد |
|---------------------------|--------|--------|
| FeePlan | Done | `FeePlanTests` · UI `/dashboard/fees` |
| Invoice / Payment | Done | `InvoiceTests` · `PaymentTests` · enrollments Staff |
| Debt report | Done | `DebtorTests` · UI `/dashboard/debtors` |
| Receipt | Done | `ReceiptPdfTests` · دانلود PDF رسید |
| **سناریوی یکپارچهٔ ترم پایلوت** | Done | `GateDIntegrationTests` |
| Build BE | Done | `scripts/gate-ops-verify.ps1` (پس از P068) |

## سناریوی Staff / Director (پایلوت وصول دستی)

مسیر UI روی staging/dev؛ همان جریانی که تست یکپارچه API ثابت می‌کند:

1. **ترم** — `/dashboard/terms` → ترم پایلوت Open
2. **کلاس + ثبت‌نام** — کلاس روی همان ترم؛ دانش‌آموز enroll
3. **شهریه** — `/dashboard/fees` → FeePlan کلاس
4. **فاکتور** — enrollments → صدور Invoice
5. **بدهکاران** — `/dashboard/debtors` → Overdue پس از سررسید
6. **وصول دستی** — ثبت Cash/Card/Transfer تا Paid
7. **رسید** — دانلود `receipt.pdf`
8. **درآمد ترم** — `/dashboard/revenue?termId=` → paid = net

## امضای ops (2026-08-15)

| ردیف | وضعیت | شواهد |
|------|--------|--------|
| ≥۱ FeePlan روی کلاس پایلوت | Done | `GateDIntegrationTests.P068_Pilot_term_manual_collection_end_to_end` |
| ≥۱ Invoice صادرشده و Paid با وصول دستی | Done | همان تست — partial + remainder → Paid |
| ≥۱ ردیف بدهکار Overdue سپس پاک‌شده | Done | همان تست — `status=Overdue` قبل/بعد پرداخت |
| ≥۱ Receipt PDF معتبر | Done | همان تست — `%PDF` |
| گزارش درآمد ترم Director | Done | همان تست — paidTotal = netTotal |
| دانش‌آموز وضعیت Paid می‌بیند | Done | `GET /api/Invoices/mine` |
| Sev-1 billing باز | Done | suite کامل سبز |
| PSP واقعی / درگاه production | **Out — اختیاری P064 sandbox** | فلگ خاموش پیش‌فرض |
| Deploy میدانی روی VPS | **Pre-deploy** | `USER_TODO.md` |

### فرمان‌های تأیید سریع

```powershell
# از ریشهٔ ریپو — Gate A + B + C + D + full suite + FE build
./scripts/gate-ops-verify.ps1

# فقط Gate D
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateDIntegrationTests
```

## Out of scope (P068)

- PSP واقعی (زرین‌پال و غیره)
- Classroom mute/kick / TURN میدانی (Gate E)
- مسیر ۹ قدمی روی کلاس واقعی (Gate F)
- Native app / LTI / AI
