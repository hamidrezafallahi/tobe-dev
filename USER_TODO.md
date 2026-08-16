# Ops checklist — آنچه شما باید تأمین / امضا کنید

> ممیزی 2026-08-16 نسبت به `ROADMAP.md` + `EXECUTION_REPORT.md`.  
> فازهای کد P001–P100 (به‌جز P091 اختیاری) در ریپو Done هستند.  
> موارد زیر را Agent نمی‌تواند به‌جای شما «واقعی» کند.

## A) برای ادعای عمومی Gate F (الزامی اگر می‌خواهید «سایت کامل» بگویید)

- [ ] **۳ کلاس واقعی** روی staging/prod بدون اکسل — جدول میدانی `PILOT_P098.md` را تیک بزن (امضا + تاریخ).
- [ ] بعد از تیک بالا: چک‌باکس‌های **ROADMAP.md §8 Gate F** را `[x]` کن.
- [ ] در `GATE_F.md` توکن را از `P100_PUBLIC_CLAIM_WITHHELD` به `P100_PUBLIC_CLAIM_ALLOWED` عوض کن (فقط بعد از دو بند بالا).

## B) پایداری AV / شبکه (pre-deploy)

- [ ] تست **دو شبکه NAT** (Wi‑Fi + hotspot) طبق `TURN.md` — ستون Pass را تیک بزن.
- [ ] روی VPS: `TURN_EXTERNAL_IP` = IP عمومی و `WebRtc__Turn__Urls=turn:<ip>:3478` با یوزر/پسورد درست.

## C) Backup روی محیط واقعی

- [ ] یک‌بار **restore روی کپی staging** طبق `BACKUP.md` + `./scripts/backup-restore-drill.ps1` — ردیف‌های staging را تیک بزن.
- [ ] برنامهٔ روزانهٔ `pg_dump` + نگهداری dump خارج از دیسک VPS.

## D) استقرار VPS (اگر هنوز نرفته‌اید)

- [ ] Clone `languageInstitute-prod` به `/opt/institute`
- [ ] `.env` پر از secrets واقعی (`JWT_KEY` ≥32، پسورد DB، `DOMAIN_NAME`, Docker Hub)
- [ ] DNS A → VPS
- [ ] GitHub secrets روی Compose: `DOCKER_USERNAME`, `DOCKERHUB_TOKEN`, `VPS_*`, `SSH_PRIVATE_KEY`
- [ ] چرخش پسورد seed بعد از اولین لاگین (`/account/password`)

## E) اختیاری (عمداً عقب / خارج از ادعای Gate F)

- [ ] **P091** Parent/Guardian portal (P2) — اگر نیاز محصولی دارید بگویید شروع شود.
- [ ] UI ثبت‌نام عمومی دانش‌آموز — API هست؛ UI عمومی ساخته نشده (قدم ۱ PRODUCT با Staff کافی است).

---

## وضعیت فازهای ROADMAP (خلاصه ممیزی)

| محدوده | وضعیت |
|--------|--------|
| P001–P078, P080–P090, P092–P100 | **Done در کد** |
| P079 LiveSession↔Occurrence | **Done در کد** (`LiveSessionOccurrenceTests` + open اجباری) — قبلاً در گزارش «باز» مانده بود |
| P091 Parent | **عمداً Not started (P2)** |
| Gate A–E automated | **Done** (اسناد `GATE_*.md`) |
| Gate F ادعای عمومی | **Withheld** تا بند A |

## Local run (توسعه‌دهنده)

```bash
cp .env.example .env
docker compose -f docker-compose.dev.yml up -d --build
```

- Site: http://localhost:8088  
- API: http://localhost:8080/swagger  
- FE: http://localhost:3000  

Seed password: `ChangeMe!123` (director / teacher / student / staff / developer `@institute.local`)

## Classroom logs
`docker logs institute-backend-dev 2>&1 | grep Classroom`  
Events: `Classroom join` / `Classroom leave` / `Classroom disconnect` / `Classroom signal error`.
