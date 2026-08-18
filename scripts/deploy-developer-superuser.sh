#!/usr/bin/env bash
set -euo pipefail

ROOT=/opt/tobe-dev-build
cd "$ROOT"

test -f FrontEnd/lib/utils.ts
grep -q 'role === "Developer"' FrontEnd/lib/utils.ts
grep -q DeveloperElevatedRoles BackEnd/Application/Common/Interfaces/IAppDbContext.cs
grep -q DeveloperElevatedRoles BackEnd/Application/Features/Identity/IdentityHandlers.cs

SITE_NAME="$(python3 - <<'PY'
from pathlib import Path
for ln in Path('/opt/institute/.env').read_text(encoding='utf-8').splitlines():
    if ln.startswith('NEXT_PUBLIC_SITE_NAME='):
        print(ln.split('=',1)[1].strip().strip('"').strip("'"))
        break
else:
    print('کالج زبان tobe')
PY
)"

SHA="dev-superuser-$(date +%Y%m%d%H%M%S)"
echo "SHA=$SHA SITE_NAME=$SITE_NAME"

docker compose -p institute -f /opt/institute/docker-compose.prod.yml stop frontend backend || true

DOCKER_BUILDKIT=1 docker build --no-cache \
  -f BackEnd/Dockerfile.prod \
  -t "hamidrezafalahi/institute-backend:$SHA" \
  BackEnd

DOCKER_BUILDKIT=1 docker build --no-cache \
  -f FrontEnd/Dockerfile.prod \
  --build-arg NEXT_PUBLIC_SITE_URL=https://hamidrezafallahi.ir \
  --build-arg "NEXT_PUBLIC_SITE_NAME=$SITE_NAME" \
  --build-arg INTERNAL_SERVER_SIDE_API_URL=http://backend:8080 \
  -t "hamidrezafalahi/institute-frontend:$SHA" \
  FrontEnd

cd /opt/institute
if grep -q "^BACKEND_IMAGE_TAG=" .env; then
  sed -i "s/^BACKEND_IMAGE_TAG=.*/BACKEND_IMAGE_TAG=$SHA/" .env
else
  echo "BACKEND_IMAGE_TAG=$SHA" >> .env
fi
if grep -q "^FRONTEND_IMAGE_TAG=" .env; then
  sed -i "s/^FRONTEND_IMAGE_TAG=.*/FRONTEND_IMAGE_TAG=$SHA/" .env
else
  echo "FRONTEND_IMAGE_TAG=$SHA" >> .env
fi

docker compose -p institute -f docker-compose.prod.yml up -d backend frontend
sleep 18
docker ps --filter name=institute-backend --format '{{.Names}} {{.Image}} {{.Status}}'
docker ps --filter name=institute-frontend --format '{{.Names}} {{.Image}} {{.Status}}'
echo DEVELOPER_SUPERUSER_DEPLOY_OK
