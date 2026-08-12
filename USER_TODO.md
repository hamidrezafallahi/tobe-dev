# Ops checklist (VPS)

1. Clone `languageInstitute-prod` to `/opt/institute`
2. Copy `.env.example` → `.env` and fill secrets (`JWT_KEY`, DB password, `DOMAIN_NAME`, Docker Hub user)
3. Point DNS A record to VPS
4. Add GitHub secrets on **LanguageInstitute-Compose**: `DOCKER_USERNAME`, `DOCKERHUB_TOKEN`, `VPS_HOST`, `VPS_USER`, `VPS_PORT`, `SSH_PRIVATE_KEY`
5. Push to `master` to build/push images and SSH-deploy with SHA tags
6. Rotate seed passwords after first login
