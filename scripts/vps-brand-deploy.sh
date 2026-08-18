#!/bin/bash
set -euo pipefail
# UTF-8 brand lines (base64 of NEXT_PUBLIC_SITE_NAME / Smtp / Institute)
# کالج زبان tobe
BRAND_B64="TkVYVF9QVUJMSUNfU0lURV9OQU1FPNurbdiq2Ycg2LLYp9mGIHRvYmUKU210cF9fRnJvbU5hbWU92qPZqNin2Kcg2LLYp9mGIHRvYmUKSW5zdGl0dXRlX19EaXNwbGF5TmFtZT3ao9mo2KfYpyDYsjin2YYgdG9iZQo="

cd /opt/institute
sed -i '/^NEXT_PUBLIC_SITE_NAME=/d;/^Smtp__FromName=/d;/^Institute__DisplayName=/d' .env
echo "$BRAND_B64" | base64 -d >> .env
python3 -c "t=open('/opt/institute/.env',encoding='utf-8').read(); assert 'کالج زبان tobe' in t; print('env_utf8_ok')"

cd /opt/tobe-dev-build
git fetch --depth 1 origin master
git reset --hard origin/master
SHA=$(git rev-parse HEAD)
echo "SHA=$SHA"
echo "$SHA" > /opt/institute/.image-sha
sed -i "s/^FRONTEND_IMAGE_TAG=.*/FRONTEND_IMAGE_TAG=$SHA/" /opt/institute/.env
sed -i "s/^BACKEND_IMAGE_TAG=.*/BACKEND_IMAGE_TAG=$SHA/" /opt/institute/.env

cd /opt/institute
git pull --ff-only origin master || true
if ! grep -q 'Institute__DisplayName' docker-compose.prod.yml; then
  sed -i '/Billing__ActivateOnPay:/i\      Institute__DisplayName: ${Institute__DisplayName:-کالج زبان tobe}' docker-compose.prod.yml
fi

docker compose -p institute -f docker-compose.prod.yml stop frontend backend nginx || true

cd /opt/tobe-dev-build
SITE_NAME=$(printf '%s' 'کالج زبان tobe')
DOCKER_BUILDKIT=1 docker build --no-cache -f BackEnd/Dockerfile.prod -t "hamidrezafalahi/institute-backend:$SHA" BackEnd
DOCKER_BUILDKIT=1 docker build --no-cache -f FrontEnd/Dockerfile.prod \
  --build-arg NEXT_PUBLIC_SITE_URL=https://hamidrezafallahi.ir \
  --build-arg "NEXT_PUBLIC_SITE_NAME=$SITE_NAME" \
  --build-arg INTERNAL_SERVER_SIDE_API_URL=http://backend:8080 \
  -t "hamidrezafalahi/institute-frontend:$SHA" FrontEnd

cd /opt/institute
docker compose -p institute -f docker-compose.prod.yml up -d
sleep 15
python3 -c "import urllib.request; h=urllib.request.urlopen('https://hamidrezafallahi.ir/').read().decode('utf-8','ignore'); print('page_has_brand', 'کالج زبان tobe' in h)"
docker exec institute-backend-prod printenv Institute__DisplayName
echo FINAL_BRAND_OK
