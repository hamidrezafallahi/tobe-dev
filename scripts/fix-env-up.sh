#!/usr/bin/env bash
set -euo pipefail

export BRAND_B64="${BRAND_B64:?missing BRAND_B64}"

cd /opt/institute

python3 <<'PY'
from pathlib import Path
import base64, os

keys = (
    "NEXT_PUBLIC_SITE_NAME=",
    "Smtp__FromName=",
    "Institute__DisplayName=",
)
text = Path("/opt/institute/.env").read_bytes().decode("utf-8", errors="ignore")
lines = [ln for ln in text.splitlines() if not any(ln.startswith(k) for k in keys)]
clean = []
for ln in lines:
    if not ln or ln.startswith("#") or "=" not in ln:
        clean.append(ln)
        continue
    k = ln.split("=", 1)[0]
    if all(ord(c) < 128 for c in k):
        clean.append(ln)

brand = base64.b64decode(os.environ["BRAND_B64"]).decode("utf-8")
out = "\n".join(clean).rstrip() + "\n" + brand
Path("/opt/institute/.env").write_text(out, encoding="utf-8")
print(brand)
print("fixed_env_ok")
PY

SHA="$(cat /opt/institute/.image-sha 2>/dev/null || echo dde7cbb93cdbbf6d26740df1c3b499e4be172946)"

if grep -q "^FRONTEND_IMAGE_TAG=" .env; then
  sed -i "s/^FRONTEND_IMAGE_TAG=.*/FRONTEND_IMAGE_TAG=$SHA/" .env
else
  echo "FRONTEND_IMAGE_TAG=$SHA" >> .env
fi
if grep -q "^BACKEND_IMAGE_TAG=" .env; then
  sed -i "s/^BACKEND_IMAGE_TAG=.*/BACKEND_IMAGE_TAG=$SHA/" .env
else
  echo "BACKEND_IMAGE_TAG=$SHA" >> .env
fi

if ! docker image inspect "hamidrezafalahi/institute-backend:$SHA" >/dev/null 2>&1 \
  || ! docker image inspect "hamidrezafalahi/institute-frontend:$SHA" >/dev/null 2>&1; then
  cd /opt/tobe-dev-build
  git fetch --depth 1 origin master
  git reset --hard origin/master
  SHA="$(git rev-parse HEAD)"
  echo "$SHA" > /opt/institute/.image-sha
  SITE_NAME="$(python3 -c "import base64,os; print(base64.b64decode(os.environ['BRAND_B64']).decode().splitlines()[0].split('=',1)[1].strip(chr(34)))")"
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
  sed -i "s/^FRONTEND_IMAGE_TAG=.*/FRONTEND_IMAGE_TAG=$SHA/" /opt/institute/.env
  sed -i "s/^BACKEND_IMAGE_TAG=.*/BACKEND_IMAGE_TAG=$SHA/" /opt/institute/.env
fi

cd /opt/institute
docker compose -p institute -f docker-compose.prod.yml config >/tmp/compose-config-check.txt
docker compose -p institute -f docker-compose.prod.yml up -d
sleep 12
python3 -c "import urllib.request; h=urllib.request.urlopen('https://hamidrezafallahi.ir/').read().decode('utf-8','ignore'); print('page_has_fa', '\u06a9\u0627\u0644\u062c' in h); print('page_has_tobe', 'tobe' in h.lower())"
docker exec institute-backend-prod printenv Institute__DisplayName || true
docker exec institute-frontend-prod printenv NEXT_PUBLIC_SITE_NAME || true
echo FINAL_BRAND_OK
