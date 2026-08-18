#!/usr/bin/env bash
set -euo pipefail

cd /opt/tobe-dev-build
git fetch --depth 1 origin master
git reset --hard origin/master
SHA="$(git rev-parse HEAD)"
echo "SHA=$SHA"
test -f FrontEnd/lib/audioOutputRoute.ts
grep -q toggleSpeaker FrontEnd/hooks/useWebRtcMesh.ts
grep -q SpeakerOnIcon FrontEnd/components/organisms/ClassroomShell.tsx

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
echo "SITE_NAME=$SITE_NAME"

# Free RAM for Next build
docker compose -p institute -f /opt/institute/docker-compose.prod.yml stop frontend || true

DOCKER_BUILDKIT=1 docker build --no-cache \
  -f FrontEnd/Dockerfile.prod \
  --build-arg NEXT_PUBLIC_SITE_URL=https://hamidrezafallahi.ir \
  --build-arg "NEXT_PUBLIC_SITE_NAME=$SITE_NAME" \
  --build-arg INTERNAL_SERVER_SIDE_API_URL=http://backend:8080 \
  -t "hamidrezafalahi/institute-frontend:$SHA" \
  FrontEnd

cd /opt/institute
if grep -q "^FRONTEND_IMAGE_TAG=" .env; then
  sed -i "s/^FRONTEND_IMAGE_TAG=.*/FRONTEND_IMAGE_TAG=$SHA/" .env
else
  echo "FRONTEND_IMAGE_TAG=$SHA" >> .env
fi
echo "$SHA" > /opt/institute/.image-sha-frontend

docker compose -p institute -f docker-compose.prod.yml up -d frontend
sleep 12
docker ps --filter name=institute-frontend --format '{{.Names}} {{.Image}} {{.Status}}'
python3 - <<'PY'
import urllib.request
h = urllib.request.urlopen('https://hamidrezafallahi.ir/').read().decode('utf-8','ignore')
print('page_ok', 'tobe' in h.lower())
PY
echo SPEAKER_FE_DEPLOY_OK
