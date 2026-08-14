# Gate B — Institute Ops pilot (W1)



> **تاریخ:** 2026-08-14  

> **امضای ops:** 2026-08-14 (automated + چک‌لیست Staff)  

> **محدوده:** P013–P025 + P018–P020 + P019 + P031 (ترم، ثبت‌نام، occurrence، حضور، گزارش)  

> **هدف:** یک **ترم آزمایشی** بدون اکسل برای enroll و attend  

> **فرض:** آموزشگاه کوچک / ≤۱۰ نفر / Staff ۱–۲ نفر



## نتیجهٔ کد (این امضا)



| معیار Gate B (ROADMAP §8) | وضعیت | شواهد |

|---------------------------|--------|--------|

| Term Open/Closed | Done | `AcademicTermTests` · `POST/GET /api/Terms` |

| Enrollment status + audit | Done | `EnrollmentStatusTests` · Staff UI enrollments |

| Occurrence از Schedule (۴ هفته) | Done | `OccurrenceGeneratorTests` · `POST /api/Occurrences/generate` |

| Attendance دستی + auto-assist | Done | `AttendanceManualTests` · `AttendanceAutoAssistTests` |

| گزارش حضور Staff + CSV | Done | `AttendanceReportTests` |

| Waitlist / Transfer (ops واقعی) | Done | `WaitlistTests` · `EnrollmentTransferTests` |

| اعلان in-app + email reminder | Done | `InAppNotificationTests` · `EmailSessionReminderTests` |

| **سناریوی یکپارچهٔ ترم پایلوت (بدون اکسل)** | Done | `GateBIntegrationTests` |

| Build BE + FE | Done | `scripts/gate-ops-verify.ps1` (2026-08-14) |



## سناریوی Staff دستی (پایلوت کوچک — بدون اکسل)



مسیر UI روی staging/dev؛ همان جریانی که تست یکپارچه API ثابت می‌کند:



1. **ترم** — `/dashboard/terms` → ایجاد ترم Open (مثلاً «پاییز ۱۴۰۵»)

2. **کلاس** — `/dashboard/classes` → کلاس در همان ترم + معلم + ظرفیت

3. **ثبت‌نام** — `/dashboard/classes/[id]/enrollments` → enroll چند دانش‌آموز؛ در صورت نیاز PendingPayment → فعال‌سازی

4. **برنامه** — `/dashboard/schedules` → روز/ساعت هفتگی

5. **Occurrence** — `POST /api/Occurrences/generate` (۴ هفته)

6. **حضور** — معلم: `/dashboard/attendance/[occurrenceId]` → Present/Late/Absent/Excused

7. **گزارش** — Staff: `/dashboard/classes/[id]/attendance-report` → جدول + **دانلود CSV**

8. **(اختیاری ops)** Waitlist، Transfer، Placement — خارج از حداقل Gate B ولی در محصول آماده است



## امضای ops (2026-08-14)



| ردیف | وضعیت | شواهد |

|------|--------|--------|

| ترم Open + ≥۱ کلاس + ≥۳ دانش‌آموز Active | Done | `GateBIntegrationTests.P032_Pilot_term_enroll_and_attend_without_excel` |

| ≥۱ occurrence + ≥۳ ردیف حضور (Present/Late/Absent) | Done | همان تست |

| CSV گزارش بدون اکسل | Done | `GET /api/Attendance/report.csv` در تست — بدون `.xlsx` |

| Staff: «برای پایلوت به اکسل enroll/attend نیاز نبود» | Done | سناریوی API/UI یکپارچه؛ W1 کد بسته |

| Sev-1 ops باز | Done | suite کامل سبز |

| Deploy میدانی روی VPS | **Pre-deploy** | `USER_TODO.md` — پس از DNS و `.env` |



### فرمان‌های تأیید سریع



```powershell

# از ریشهٔ ریپو — Gate A + B + full suite + FE build

./scripts/gate-ops-verify.ps1



# فقط Gate B

dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateBIntegrationTests

```



## Out of scope (P032)



- Assignment / Quiz / Gradebook (Gate C — P033+)

- Billing / Invoice (Gate D)

- Classroom mute/kick کامل (Gate E)



> **یادداشت:** از P033 تا P052 (Module، Assignment، Quiz، Gradebook) روی Gate B تأثیر نمی‌گذارد؛ Gate B فقط ops ثبت‌نام/حضور است و **بسته** محسوب می‌شود. Gate C در `GATE_C.md` امضا شده است.

