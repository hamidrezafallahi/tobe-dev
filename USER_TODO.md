# Ops checklist (VPS)

1. Clone `languageInstitute-prod` to `/opt/institute`
2. Copy `.env.example` → `.env` and fill secrets (`JWT_KEY`, DB password, `DOMAIN_NAME`, Docker Hub user)
3. Point DNS A record to VPS
4. Add GitHub secrets on **LanguageInstitute-Compose**: `DOCKER_USERNAME`, `DOCKERHUB_TOKEN`, `VPS_HOST`, `VPS_USER`, `VPS_PORT`, `SSH_PRIVATE_KEY`
5. Push to `master` to build/push images and SSH-deploy with SHA tags
6. Rotate seed passwords after first login (`/account/password`). Production refuses default `ChangeMe!123` unless `Seed:AllowDefaultPasswordInProduction=true` (do not enable).
7. Set `TURN_EXTERNAL_IP` to the VPS public IP and confirm `WebRtc__Turn__Urls=turn:<public-ip>:3478`
8. Classroom smoke (from a machine that can reach staging):
   - `cd FrontEnd && API_URL=https://<api> npm run smoke:signal`
   - See `GATE_A.md` for the 5-user NAT checklist

## Classroom logs
`docker logs institute-backend-dev 2>&1 | grep Classroom`  
Events: `Classroom join` / `Classroom leave` / `Classroom disconnect` / `Classroom signal error`.

