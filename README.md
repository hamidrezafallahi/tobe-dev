# Language Institute — Develop monorepo

Local image build/push and SSH deployment without Actions: [راهنمای انتشار محلی](docs/implementation/LOCAL-RELEASE-FA.md).
Agent tool discovery and content authoring: [MCP integration](docs/mcp/CONTENT-AUTHORING.md).

## Repos
| Repo | Role |
|------|------|
| `LanguageInstitute-Compose` (this) | Source + CI (build/push Docker Hub by SHA) |
| `tobe-prod` | Ops only — compose/nginx/deploy on VPS `/opt/tobe-prod` |

## Stack
- **Frontend:** Next.js 15, Tailwind, TypeScript, Redux Toolkit + RTK Query, Atomic Design, SignalR + WebRTC classroom
- **Backend:** ASP.NET Core 10, Clean Architecture, DDD, MediatR, EF Core Code-First (PostgreSQL)
- **Edge:** nginx (API + `/hubs` WebSockets + BFF `/auth`)

## Roles
Developer, Director, Staff, Teacher, Student

## Local run
```bash
cp .env.example .env
docker compose -f docker-compose.dev.yml up -d --build
```
- Site (nginx): http://localhost:8088
- API direct: http://localhost:8080/swagger
- Frontend: http://localhost:3000

### Seed logins (password `ChangeMe!123`)
- `director@institute.local`
- `teacher@institute.local`
- `student@institute.local`
- `staff@institute.local`
- `developer@institute.local`

## Classroom core
Live sessions via REST + SignalR hub `/hubs/classroom` (capacity 10), WebRTC mesh AV, chat, whiteboard, shared library media.

TURN (coturn):
- **Dev:** `docker-compose.dev.yml` on UDP/TCP `3478` (`TURN_EXTERNAL_IP=127.0.0.1`)
- **Prod/staging:** `deploy/coturn/docker-compose.yml` + **[TURN.md](./TURN.md)** (P069 — firewall, env, two-network NAT checklist)

Browsers get ICE servers from `GET /api/LiveSessions/ice-servers`.

### Classroom smoke (P009)
From `FrontEnd/` with API already running:

```bash
npm run smoke:signal
# optional (needs Playwright browsers):
npx playwright install chromium
npm run smoke:av
npm run smoke:ui-join
```

Env: `API_URL` (default `http://localhost:8080`), `SITE_URL` (default `http://localhost:8088`).

Backend tests (AuthZ, unique enroll, capacity, join, close):

```bash
dotnet test BackEnd/LanguageInstitute.sln
```

### Backup / restore (P092)
See **[BACKUP.md](./BACKUP.md)**. Dump Postgres from Docker (`scripts/backup-db.ps1`); restore is destructive (`scripts/restore-db.ps1 -Force`). Practiced restore:

```powershell
./scripts/backup-restore-drill.ps1
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter BackupRestoreTests
```

### Rate limit (P093)
Auth login/register/refresh and assignment submit return **429** after the window (`RateLimiting:*` in API config). Nginx: `identity` 1r/s, `upload` 2r/s. Chat spam stays at P077 (5 messages / 10s) — do not `limit_req` `/hubs/`.

```powershell
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter RateLimitTests
```

### Accessibility (P094)
Keyboard skip-link, visible focus, form labels, and contrast on main shells. Checklist: **[A11Y.md](./A11Y.md)**.

```powershell
npm run smoke:a11y --prefix FrontEnd
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter A11yTests
```

### Institute policy flags (P095)
Billing, SMTP, rate-limit, and certificate thresholds live in **config** (`appsettings.json` / `.env`). **Developer** views them at `/dashboard/features` (`GET /api/Features`). Change env and restart the API — there is no runtime toggle.

```powershell
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter FeatureFlag
```

### Director dashboard (P096)
One **Director** page: `/dashboard/director` — term snapshot of capacity fill, recorded attendance, collections remaining, and simple churn (`Dropped / (Active + Dropped)`). API: `GET /api/DirectorDashboard?termId=`.

```powershell
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter DirectorDashboardTests
```

### Developer tools vs teaching UI (P097)
The Developer role is **not** Staff/Director in the teaching UI. Sidebar is tools-only (flags, session quality). Educational Director APIs (dashboard, audit, term revenue) return **403** for Developer. Staff CRUD APIs remain for break-glass; they are not linked in the Developer nav.

```powershell
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter DeveloperAccessTests
npm run smoke:developer --prefix FrontEnd
```

### P098 three-class pilot (PRODUCT §8)
Automated proxy: three classes walk the nine PRODUCT steps on TestServer. Field sign-off of three live institute classes stays in `PILOT_P098.md` and does **not** equal Gate F (P100).

```powershell
./scripts/pilot-p098-verify.ps1
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter PilotP098Tests
```

### P099 feature freeze
Bugfix only until a **field-signed** Gate F. Staff create-user must send a password (PRODUCT step 1). No new features. P100 checklist exists; public claim is withheld.

```powershell
./scripts/freeze-p099-verify.ps1
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter FreezeP099Tests
npm run smoke:freeze --prefix FrontEnd
```

### P100 Gate F
Checklist for PRODUCT §8 + Audit/Certificate/Backup/Sev-1. Automated 9-step path is green. **Public claim is withheld** until `PILOT_P098.md` field table is signed. ROADMAP §8 Gate F boxes stay empty on purpose.

```powershell
./scripts/gate-f-verify.ps1
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateFTests
```

## Public site (courses, teachers, reviews, placement requests)
| Page | Route | Managed in dashboard |
|------|-------|----------------------|
| Courses (cards → detail) | `/courses`, `/courses/[id]` | `/dashboard/course-pages` (public text per catalog course; level/sessions/fee/open classes come from the catalog) |
| Teachers (cards → detail + reviews) | `/teachers`, `/teachers/[id]` | `/dashboard/teacher-profiles` (one profile per Teacher user: languages × CEFR levels, Online/InPerson/Private/SemiPrivate/Group) |
| Placement request (تعیین سطح) | `/placement-request` | `/dashboard/placement-requests` (newest first, status + staff note) |
| About us | `/about` (placeholder copy + institute reviews) | — |
| Educational articles | `/grammar` (existing grammar lessons) | `/dashboard/grammar` |
| Reviews moderation | — | `/dashboard/reviews` |

- Only **published** teacher/course profiles are public. Reviews: logged-in **Student** only; a teacher review needs an enrollment in that teacher's class; public after Staff approval; editing sends it back to moderation; public name is "First L.".
- Placement request is anonymous (`POST /api/PlacementRequests`, rate limit `RateLimiting:PublicForm*`), saved first, then an SMS (Kavenegar) goes to `Sms:PlacementNotifyNumbers` (default `09121111111`). Enable with `Sms__Enabled=true` + `Sms__ApiKey` (+ optional `Sms__Sender`). SMS failure never loses the request; status is shown in the dashboard.
- DB: API startup applies registered `AppDbContext` migrations before seeding. A fresh PostgreSQL database is initialized by `20261218124742_CourseClassBaseline`; existing databases receive pending migrations automatically. The configured database user must have the necessary DDL permissions (and database creation permission if the database does not exist). Databases from an independent development history must be recreated or explicitly reconciled first. The separate optional MCP identity database still requires explicit migration.

```powershell
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter PublicSiteTests
```

## Product docs (source of truth)
| Doc | Purpose |
|-----|---------|
| [PRODUCT.md](./PRODUCT.md) | What we build / what we refuse to build |
| [DOMAIN.md](./DOMAIN.md) | Entities, relations, invariants |
| [ROADMAP.md](./ROADMAP.md) | 100 execution phases + gates (P001–P100) |
| [EXECUTION_REPORT.md](./EXECUTION_REPORT.md) | گزارش اجرایی: تصمیم AV، صف ریسک، حلقه بیلد، پرامپت P001–P050 |
| [GATE_A.md](./GATE_A.md) | چک‌لیست Gate A (W0) |
| [GATE_B.md](./GATE_B.md) | چک‌لیست Gate B (W1 — enroll/attend بدون اکسل) |
| [GATE_C.md](./GATE_C.md) | چک‌لیست Gate C (W2 — ماژول+تکلیف+آزمون+کارنامه) |
| [GATE_D.md](./GATE_D.md) | چک‌لیست Gate D (W3 — وصول دستی ترم پایلوت) |
| [FIELD_P083.md](./FIELD_P083.md) | P083 — ۲۰ جلسهٔ داخلی + چک‌لیست شبکه / گزارش Join |
| [GATE_E.md](./GATE_E.md) | چک‌لیست Gate E (W4 — Join ≥95% + mute/kick) |
| [GATE_F.md](./GATE_F.md) | P100 — چک‌لیست Gate F؛ ادعای عمومی withheld تا پایلوت واقعی |
| [PILOT_P098.md](./PILOT_P098.md) | P098 — گزارش پایلوت ۳ کلاس (۹ قدم PRODUCT؛ automated ≠ Gate F) |
| [FREEZE_P099.md](./FREEZE_P099.md) | P099 — فریز فیچر + موجودی Sev پایلوت (≠ Gate F) |
| [TURN.md](./TURN.md) | TURN prod/staging + تست NAT دو شبکه (P069) |
| [BACKUP.md](./BACKUP.md) | Backup/restore Postgres + runbook و drill (P092) |
| [A11Y.md](./A11Y.md) | چک‌لیست accessibility پایه (P094) |
| [FrontEnd/SEO_PHASES.md](./FrontEnd/SEO_PHASES.md) | برنامهٔ فازبندی SEO فرانت، بدون تغییر منطق محصول |
| [FrontEnd/SEO_WORKLOG.md](./FrontEnd/SEO_WORKLOG.md) | گزارش شواهد اجرای فازهای SEO |
