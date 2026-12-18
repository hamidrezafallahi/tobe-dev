> Historical checkpoint. Current repair implementation and validation: [consolidated repair report](../implementation/TOBE-FINAL-REPAIR-REPORT.md).

# TOBE-FINAL-03 local implementation status

## Continued local identity work

The login handler now evaluates a bounded union of username/email/phone candidates, verifies passwords, and authenticates only one matching eligible account. Ambiguity fails with a generic response, without account disclosure. Both identifier and account failure budgets apply. Shared-phone regression tests cover distinct passwords, identical passwords, unique-username disambiguation and wrong passwords.

Public registration now requires a valid phone, permits an absent username, retains nationality independently, and accepts an explicit phone country code through the existing REST/BFF flow. The form has localized country selection; backend libphonenumber performs E.164 normalization with country context. Focused normalization tests cover US/GB national input, international input, Persian digits and an invalid region. Login messages describe shared-contact disambiguation.

These are partial TOBE-FINAL-01 changes, not final identity acceptance. Administrator create/update and workbook validation now accept missing usernames while preserving nationality checks; create/update require a phone. Shared email checks were removed from registration, administrative writes and account restoration. The runtime User mapping now uses a nonunique email index. The obsolete bounded full-user scan for contact reservations was removed. The old migration chain and snapshot still describe email uniqueness: a reviewed clean baseline is still required before PostgreSQL acceptance. No database was changed and no schema migration was generated prematurely.

Administrator UI and workbook help now describe optional usernames, mandatory phones and shared contacts. Workbook import still updates by immutable ID. The existing workbook header remains FullName: FirstName/LastName contracts and the educational architecture migration are outstanding. Phone-country selection is currently wired through public registration; administrators and workbook imports can supply international numbers with a country prefix. Shared-contact login regression cases cover both email and phone.

New tests are authored but have not passed execution: package restore failed with NU1801/NU1101 because api.nuget.org is inaccessible and required packages are missing locally. Registration and administrator TSX transpilation passed; these are syntax checks, not a full build or typecheck. The Persian/Arabic digit conversion in the workbook was verified as already correct; terminal output had rendered the Unicode characters as question marks.

## Delivered in this change

- Public bilingual `/developers/mcp`, using the existing locale cookie/provider.
- Copyable endpoint URLs and a Cursor remote configuration example without credentials.
- Public footer link and `/llms.txt` supplementary discovery document.
- Candidate Official Registry metadata in `server.json`.
- No REST integration interface, custom protocol, duplicated tool inventory, branch, commit or deployment was introduced.

## Registry publication procedure (not executed)

Official references:

- https://github.com/modelcontextprotocol/registry/blob/main/docs/modelcontextprotocol-io/quickstart.mdx
- https://github.com/modelcontextprotocol/registry/blob/main/docs/modelcontextprotocol-io/remote-servers.mdx
- https://static.modelcontextprotocol.io/schemas/2025-12-11/server.schema.json

The name `io.github.hamidrezafallahi/tobe` is a candidate, NOT a verified namespace. The owner must confirm the name, repository and release version. Download the official Windows mcp-publisher release, verify its provenance/checksum, and put it on PATH. From this directory:

```powershell
mcp-publisher validate
```

Only after explicit publication authorization, namespace owner login, production acceptance, and review of the metadata:

```powershell
mcp-publisher login github
mcp-publisher publish
```

Check the registry API for the exact published name and version afterwards. No publication has occurred. Schema validation was attempted locally but downloading the schema failed due to network access; JSON syntax alone is not schema acceptance.

## Outstanding implementation (not accepted)

TOBE-FINAL-01 and TOBE-FINAL-02 have NOT been completed by this change. Local source still contains AcademicProgram, the intermediate Course, CourseClass, and stored User.FullName. Clean baseline, final identity contracts, shared-contact authentication, data seeds and payment/Kartik acceptance require further implementation and validation. No obsolete components were removed by this change.

The existing MCP SDK owns protocol handling and per-request tool collections. Full protocol, role/scope denial, revocation, delegated consent, workload, Studio and production acceptance have NOT been established by this change. McpOAuthHosting currently rejects production OAuth activation. Do not remove that guard merely to claim readiness.

## Production workspace blocker

Writing `C:\fallahi\tobe-prod\docker\nginx\conf.d\production.conf` returned EPERM. No production files were modified. The workspace must be made writable by the host before production configuration can be completed. Its current nginx config has no dedicated MCP/protected-resource discovery ingress.

Required ingress review: send exact `/mcp`, `/mcp/user`, `/mcp/service`, protected-resource metadata paths and authorization-server metadata to the existing backend. Preserve Host, Authorization, Accept and MCP headers, use HTTP/1.1, disable buffering/caching, forward HTTPS accurately and allow streamed responses. Existing `/api/` routing must continue to carry the identity issuer/token/authorize/JWKS paths. Preserve SSL/ACME, LiveKit, TURN and callbacks. Validate trusted proxy handling in the backend before enabling protected endpoints.

## Local checks and environment blockers

- Backend `dotnet build --no-restore`: failed with missing restored PhoneNumbers and Microsoft.Extensions.Configuration assemblies, despite references in Application.csproj.
- TypeScript `npx tsc --noEmit`: failed on missing livekit-client and an obsolete generated `.next/dev/types` reference to course-pages, with downstream implicit-any errors. No errors pointed at the new documentation components.
- Frontend `npm run build`: failed fetching Google fonts and resolving livekit-client. Installed Next.js reports 16.3.0 while package.json requests 16.4.1; dependencies are not synchronized.
- Docker CLI exists, but Docker Desktop Linux daemon is unavailable. No disposable PostgreSQL test was run and no database was reset.
- Schema download failed. Registry metadata has not passed schema validation.
- Live Kartik, HTTPS production ingress and independent authenticated remote MCP acceptance were not run.

After enabling required package network access, restore existing dependencies without changing package versions or regenerating the lock unnecessarily. Start Docker Desktop for isolated database acceptance. Do not treat successful restore/build as completion of the outstanding features.

## Subsequent integration and deployment (owner-run only)

Review changes first:

```powershell
git -C C:\fallahi\tobe-dev diff
git -C C:\fallahi\tobe-dev status --short
dotnet restore C:\fallahi\tobe-dev\BackEnd\Api\Api.csproj
dotnet build C:\fallahi\tobe-dev\BackEnd\Api\Api.csproj --no-restore -m:1 -p:UseSharedCompilation=false
Set-Location C:\fallahi\tobe-dev\FrontEnd
npm ci
npx tsc --noEmit
npm run build
```

Do not integrate or deploy this partial delivery as a finished TOBE-FINAL release. Once all outstanding stages and consolidated acceptance pass, the owner can explicitly stage reviewed files, commit and push on the existing branch. No such commands were executed. Existing production script usage is `./deploy.sh all <validated-image-sha>`; run only on the authorized deployment host after image publication and environment review. A concrete validated image SHA does not exist for this change.

No new environment variables were introduced here. Existing AgentInterface and McpIdentity activation, HTTPS origin, separate identity connection, issuer, signing/encryption certificates and approved OAuth clients must be reviewed before production activation. No private environment file was read or exposed.
