# Backup / restore — P092

> **Dep:** P068 (Gate D)  
> **هدف:** Backup/restore **تمرین‌شده** + runbook؛ نه وعدهٔ PITR/S3  
> **DoD:** restore تست‌شده (`BackupRestoreTests` + drill اسکریپت)  
> **فرض:** تک‌tenant، Postgres ۱۶ در Docker، حجم فایل روی volume `uploads`

## چه چیزی بکاپ می‌شود

| داده | کجا | ابزار |
|------|-----|--------|
| PostgreSQL (اصل) | سرویس `postgres` / `institute-postgres-dev` | `pg_dump -Fc` → `backups/*.dump` |
| فایل‌های submission | volume `uploads` (compose) | اختیاری: `tar` در همان پوشهٔ `backups/` |

پوشهٔ `backups/` در `.gitignore` است — dump را commit نکنید.

**خارج از این فاز:** WAL/PITR، pgBackRest، S3، UI بکاپ داخل اپ، soft-delete restore، تعویض object storage.

## RPO / RTO واقع‌بینانه (آموزشگاه کوچک)

| متریک | هدف عملیاتی |
|--------|-------------|
| RPO | حداکثر **۲۴ ساعت** (یک dump روزانه) |
| RTO | حدود **۳۰ دقیقه** (stop backend → restore → start) |
| Retention | **۱۴** dump آخر روی همان دیسک؛ یک کپی خارج از VPS (دیسک/ماشین دیگر) |

بدون WAL، دادهٔ بعد از آخرین dump برنمی‌گردد. قبل از restore مخرب، یک dump تازه بگیرید.

## Backup (dev compose)

از ریشهٔ ریپو، با Docker در حال اجرا:

```powershell
./scripts/backup-db.ps1
# اختیاری همراه فایل‌ها:
./scripts/backup-db.ps1 -IncludeUploads
```

خروجی نمونه: `backups/LanguageInstituteDb-20260816-0854.dump`

معادل VPS / bash (container و نام دیتابیس را با `.env` عوض کنید):

```bash
CONTAINER=institute-postgres-dev
DB=LanguageInstituteDb
USER=postgres
STAMP=$(date -u +%Y%m%d-%H%M%S)
mkdir -p backups
docker exec "$CONTAINER" pg_dump -U "$USER" -Fc -d "$DB" -f /tmp/li-backup.dump
docker cp "$CONTAINER:/tmp/li-backup.dump" "backups/${DB}-${STAMP}.dump"
docker exec "$CONTAINER" rm -f /tmp/li-backup.dump
```

Backup آنلاین است؛ backend می‌تواند روشن بماند.

## Restore (مخرب)

Restore دیتابیس فعلی را **جایگزین** می‌کند. `-Force` اجباری است.

```powershell
# 1) dump تازه از وضعیت فعلی (اگر هنوز سالم است)
./scripts/backup-db.ps1

# 2) backend را نگه دارید تا اتصال باز dropdb را خراب نکند
docker stop institute-backend-dev

# 3) restore
./scripts/restore-db.ps1 -DumpFile backups\LanguageInstituteDb-YYYYMMDD-HHmmss.dump -Force -RestartBackend
```

معادل VPS / bash:

```bash
CONTAINER=institute-postgres-dev
DB=LanguageInstituteDb
USER=postgres
DUMP=backups/LanguageInstituteDb-YYYYMMDD-HHmmss.dump

docker stop institute-backend-dev || true
docker cp "$DUMP" "$CONTAINER:/tmp/li-restore.dump"
docker exec -u postgres "$CONTAINER" psql -U "$USER" -d postgres -c \
  "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '$DB' AND pid <> pg_backend_pid();"
docker exec "$CONTAINER" dropdb -U "$USER" --if-exists "$DB"
docker exec "$CONTAINER" createdb -U "$USER" "$DB"
docker exec "$CONTAINER" pg_restore -U "$USER" --no-owner --dbname="$DB" /tmp/li-restore.dump
docker exec "$CONTAINER" rm -f /tmp/li-restore.dump
docker start institute-backend-dev
```

پس از restore: یک login Staff/Director + یک فاکتور/ثبت‌نام پایلوت را از UI چک کنید (Gate D هنوز معنا دارد).

## Drill — restore را تمرین کنید (بدون دست زدن به DB اصلی)

این مسیر یک Postgres پرتاب‌شونده می‌سازد، marker می‌نویسد، dump می‌گیرد، داده را خراب می‌کند، restore می‌کند، marker را برمی‌گرداند.

```powershell
./scripts/backup-restore-drill.ps1
# انتظار: P092_BACKUP_RESTORE_OK
```

یا از ریشهٔ ریپو:

```powershell
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter BackupRestoreTests
```

| # | قدم | Pass؟ |
|---|-----|-------|
| 1 | Docker daemon روشن است | ☐ |
| 2 | `backup-restore-drill.ps1` با `P092_BACKUP_RESTORE_OK` تمام می‌شود | ☐ |
| 3 | `BackupRestoreTests` سبز است | ☐ |
| 4 | (staging) یک dump واقعی گرفته و روی **کپی** DB restore شده | ☐ |
| 5 | کپی dump خارج از همان دیسک VPS | ☐ |

ردیف ۴–۵ pre-deploy است (`USER_TODO.md`)؛ ردیف ۲–۳ امضای کد این فاز است.

## تأیید سریع کد

```powershell
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter BackupRestoreTests
```

## Out of scope (P092)

- Parent/Guardian portal → **P091**
- Rate limit edge/API → **P093**
- Soft-delete UX / سیاست restore دامنه
- Object storage / S3
- PITR / replica
- SFU / AI / marketplace
