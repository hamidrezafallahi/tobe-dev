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

## Product docs (source of truth)
| Doc | Purpose |
|-----|---------|
| [PRODUCT.md](./PRODUCT.md) | What we build / what we refuse to build |
| [DOMAIN.md](./DOMAIN.md) | Entities, relations, invariants |
| [ROADMAP.md](./ROADMAP.md) | 100 execution phases + gates (P001–P100) |
| [EXECUTION_REPORT.md](./EXECUTION_REPORT.md) | گزارش اجرایی: تصمیم AV، صف ریسک، حلقه بیلد، پرامپت P001–P050 |
