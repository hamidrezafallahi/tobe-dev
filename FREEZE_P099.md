# FREEZE P099 — رفع Sev پایلوت + فریز فیچر

> **فاز:** P099  
> **Pri:** P0 · **Dep:** P098  
> **DoD:** فقط bugfix  
> **Out of scope:** Gate F / ادعای عمومی (P100)، Parent (P091)، بستن P079 به‌عنوان فاز جدا، SFU، فیچر جدید  
> **امضای automated:** 2026-08-16

## فریز فیچر

از این فاز تا **امضای میدانی Gate F** فقط bugfix مجاز است. فیچر جدید، Parent portal، SFU، و ادعای «سایت آموزشگاهی کامل» ممنوع است. P100 چک‌لیست را نوشت؛ `P100_PUBLIC_CLAIM_WITHHELD`.

| مجاز | ممنوع |
|------|--------|
| رفع Sev-1/Sev-2 مسیر ۹ قدمی | فیچر جدید / Wave موازی |
| رگرسیون تست مسیر پایلوت | تیک ROADMAP Gate F تا پایلوت واقعی |
| چک‌لیست `GATE_F.md` (P100) | ادعای عمومی «سایت کامل» / P091 / بستن P079 |

## موجودی Sev (کد — مسیر ۹ قدمی PRODUCT §8)

| ID | شدت | قدم | وضعیت | شواهد |
|----|------|-----|--------|--------|
| P099-S2-users | Sev-2 | ۱ Staff کاربر می‌سازد | **Fixed** | فرم `/dashboard/users` رمز نمی‌فرستاد → API 400؛ fallback `sampleUsers`. رمز اجباری + خطای واقعی + بدون دادهٔ نمونه. |
| — | Sev-1 کد | هر ۹ قدم | **هیچ** | `PilotP098Tests` + سوئیت |

## خارج از موجودی کد (عمداً P100 / ops)

این‌ها Sev کد برای فریز نیستند؛ Gate F را باز نگه می‌دارند.

| مورد | چرا این فاز نیست |
|------|------------------|
| سه کلاس زنده روی staging | جدول میدانی `PILOT_P098.md` ☐ |
| AV پشت NAT دو شبکه | `TURN.md` / `GATE_E.md` pre-deploy |
| P079 ردیف ROADMAP | رفتار open-با-occurrence در کد هست؛ بستن فاز جدا = scope creep |
| Parent portal | P091 P2 |
| ثبت‌نام عمومی UI | API `POST /api/Identity/register` هست؛ PRODUCT قدم ۱ با Staff کافی است |

## رگرسیون پایلوت

مسیر ۹ قدمی P098 پس از فیکس باید سبز بماند.

```powershell
./scripts/freeze-p099-verify.ps1

dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter FreezeP099Tests
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter PilotP098Tests
```
