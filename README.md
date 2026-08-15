# Language Institute — Develop monorepo

## Repos
| Repo | Role |
|------|------|
| `LanguageInstitute-Compose` (this) | Source + CI (build/push Docker Hub by SHA) |
| `languageInstitute-prod` | Ops only — compose/nginx/deploy on VPS `/opt/institute` |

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
| [TURN.md](./TURN.md) | TURN prod/staging + تست NAT دو شبکه (P069) |
