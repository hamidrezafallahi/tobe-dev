# Gate C — Learning loop (W2)

> **تاریخ:** 2026-08-14  
> **امضای ops:** 2026-08-14 (automated)  
> **محدوده:** P033–P052 (Module، Assignment/Submission/Grade، Quiz، Gradebook)  
> **هدف:** یک **کلاس کامل** با ماژول + تکلیف + نمره + آزمون پایه + کارنامه  
> **فرض:** آموزشگاه کوچک / ≤۱۰ نفر / بدون Billing (Gate D) / بدون SFU

## نتیجهٔ کد (این امضا)

| معیار Gate C (ROADMAP §8) | وضعیت | شواهد |
|---------------------------|--------|--------|
| Module + مسیر یادگیری | Done | `ClassModuleTests` · `ModuleContentTests` · UI `/dashboard/classes/[id]/modules` و `/learn` |
| Assignment / Submission / Grade | Done | `AssignmentTests` · `SubmissionTests` · `GradingTests` |
| Quiz پایه (MCQ/TF + Attempt) | Done | `QuizAttemptTests` · `QuizScorerTests` |
| Gradebook per class | Done | `GradebookTests` · وزن پیش‌فرض ۲۰/۴۰/۴۰ |
| **سناریوی یکپارچهٔ یک کلاس کامل** | Done | `GateCIntegrationTests` |
| Build BE + FE | Done | `scripts/gate-ops-verify.ps1` (پس از P052) |

## سناریوی Staff / معلم (پایلوت یادگیری)

مسیر UI روی staging/dev؛ همان جریانی که تست یکپارچه API ثابت می‌کند:

1. **ماژول** — `/dashboard/classes/[id]/modules` → ایجاد «Week 1» + انتشار + لینک Library/Grammar
2. **مسیر دانش‌آموز** — `/dashboard/classes/[id]/learn` → آیتم‌های منتشرشده به ترتیب
3. **تکلیف** — `/dashboard/classes/[id]/assignments` → DueAt + MaxScore؛ دانش‌آموز تحویل می‌دهد
4. **نمره** — `/dashboard/classes/[id]/assignments/[id]/grade` → Score + feedback
5. **آزمون** — `/dashboard/classes/[id]/quizzes` → MCQ/TF منتشرشده؛ یک Attempt سیستمی
6. **کارنامه** — `/dashboard/classes/[id]/gradebook` → درصد تکلیف/آزمون/نهایی

## امضای ops (2026-08-14)

| ردیف | وضعیت | شواهد |
|------|--------|--------|
| ≥۱ ماژول منتشرشده با محتوا | Done | `GateCIntegrationTests.P052_Complete_class_with_module_assignment_quiz_and_gradebook` |
| ≥۱ تکلیف تحویل‌شده و نمره‌داده‌شده | Done | همان تست — دانش‌آموز Score می‌بیند |
| ≥۱ آزمون پایلوت با نمرهٔ سیستمی | Done | همان تست |
| Gradebook ردیف دانش‌آموز با وزن پیش‌فرض | Done | homework 100 + quiz 100 → final 80 (حضور بدون occurrence = ۰) |
| Sev-1 learning باز | Done | suite کامل سبز |
| Billing / Invoice | **Out — Gate D** | شروع از P053 |
| Deploy میدانی روی VPS | **Pre-deploy** | `USER_TODO.md` |

### فرمان‌های تأیید سریع

```powershell
# از ریشهٔ ریپو — Gate A + B + C + full suite + FE build
./scripts/gate-ops-verify.ps1

# فقط Gate C
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateCIntegrationTests
```

## Out of scope (P052)

- FeePlan / Invoice / Payment (Gate D — P053+)
- Classroom mute/kick کامل (Gate E)
- Native app / LTI / AI grading
