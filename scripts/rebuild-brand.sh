#!/usr/bin/env bash
set -euo pipefail

# Ensure missing RateLimitingOptions is present (file may be copied next to this script)
OPTS="/opt/tobe-dev-build/BackEnd/Application/Common/Settings/RateLimitingOptions.cs"
if [[ ! -f "$OPTS" ]]; then
  echo "MISSING RateLimitingOptions.cs at $OPTS" >&2
  exit 1
fi

cd /opt/institute
# validate compose can read .env
docker compose -p institute -f docker-compose.prod.yml config >/tmp/compose-config-check.txt
echo compose_config_ok

cd /opt/tobe-dev-build
SHA="$(git rev-parse HEAD)"
echo "$SHA" > /opt/institute/.image-sha

SITE_NAME="$(python3 - <<'PY'
from pathlib import Path
for ln in Path('/opt/institute/.env').read_text(encoding='utf-8').splitlines():
    if ln.startswith('NEXT_PUBLIC_SITE_NAME='):
        v = ln.split('=',1)[1].strip().strip('"').strip("'")
        print(v)
        break
else:
    print('کالج زبان tobe')
PY
)"
echo "SITE_NAME=$SITE_NAME"

# Free RAM for Next build if needed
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
sed -i "s/^FRONTEND_IMAGE_TAG=.*/FRONTEND_IMAGE_TAG=$SHA/" .env
sed -i "s/^BACKEND_IMAGE_TAG=.*/BACKEND_IMAGE_TAG=$SHA/" .env
docker compose -p institute -f docker-compose.prod.yml up -d
sleep 15
python3 -c "import urllib.request; h=urllib.request.urlopen('https://hamidrezafallahi.ir/').read().decode('utf-8','ignore'); print('page_has_fa', '\u06a9\u0627\u0644\u062c' in h); print('page_has_tobe', 'tobe' in h.lower())"
docker exec institute-backend-prod printenv Institute__DisplayName || true
docker exec institute-frontend-prod printenv NEXT_PUBLIC_SITE_NAME || true
echo FINAL_BRAND_OK
