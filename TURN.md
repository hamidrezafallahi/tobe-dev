# TURN (coturn) — P069

> **Dep:** P012 / P009b  
> **هدف:** TURN در docker برای **prod/staging** + مستند تست پشت NAT دو شبکه  
> **فرض:** mesh AV، سقف ۱۰ نفر، بدون SFU / TLS-TURN اجباری در این فاز

## چه چیزی کجاست

| محیط | فایل | توضیح |
|------|------|--------|
| Dev/local | `docker-compose.dev.yml` → سرویس `coturn` | `TURN_EXTERNAL_IP=127.0.0.1` |
| Prod/staging VPS | `deploy/coturn/docker-compose.yml` | IP عمومی + credential قوی اجباری |
| API ICE | `GET /api/LiveSessions/ice-servers` | از `WebRtc:Turn:*` در env |

مرورگر iceServers را از API می‌گیرد (`ClassroomPreflight` → BFF).

## راه‌اندازی prod/staging

1. روی VPS، IP عمومی را پیدا کنید (مثلاً `curl -4 ifconfig.me`).
2. فایروال:
   - TCP **3478**
   - UDP **3478**
   - UDP **49160–49200** (relay)
3. Env (نمونه — رمز را عوض کنید):

```bash
export TURN_EXTERNAL_IP=203.0.113.10
export TURN_USERNAME=institute
export TURN_CREDENTIAL='replace-with-long-random'
export TURN_REALM=institute.local
```

4. اجرا از ریشهٔ ریپو یا کپی سرویس به `languageInstitute-prod`:

```bash
docker compose -f deploy/coturn/docker-compose.yml up -d
docker logs institute-coturn --tail 50
```

5. Backend / `.env` روی همان host:

```bash
TURN_EXTERNAL_IP=203.0.113.10
WebRtc__Turn__Urls=turn:203.0.113.10:3478
WebRtc__Turn__Username=institute
WebRtc__Turn__Credential=replace-with-long-random
```

6. تأیید API (با JWT معتبر):

```bash
curl -s -H "Authorization: Bearer <token>" https://<api>/api/LiveSessions/ice-servers
# باید stun:… و turn:<public-ip>:3478 با username/credential برگردد
```

7. Dev compose همچنان با `.env.example` کار می‌کند؛ برای VPS **هرگز** `instituteTurnDev` را در prod نگه ندارید.

## چک‌لیست تست پشت NAT دو شبکه (DoD P069)

هدف: دو کلاینت روی **دو NAT جدا** (مثلاً Wi‑Fi خانه + هات‌اسپات موبایل) AV برقرار کنند و حداقل یک پایهٔ **relay/TURN** دیده شود وقتی P2P شکست می‌خورد.

| # | قدم | Pass؟ |
|---|-----|-------|
| 1 | `TURN_EXTERNAL_IP` = IP عمومی VPS؛ پورت‌های بالا باز | ☐ |
| 2 | `ice-servers` شامل `turn:<public-ip>:3478` | ☐ |
| 3 | دستگاه A روی شبکهٔ ۱ (مثلاً Wi‑Fi) وارد کلاس | ☐ |
| 4 | دستگاه B روی شبکهٔ ۲ (مثلاً LTE/هات‌اسپات، نه همان LAN) وارد همان جلسه | ☐ |
| 5 | صوت/تصویر دوطرفه برقرار است | ☐ |
| 6 | در Chrome: `chrome://webrtc-internals` → برای PeerConnection، candidate pair فعال را ببینید؛ در شبکه‌های سخت اغلب `relay` / آدرس TURN دیده می‌شود | ☐ |
| 7 | در لاگ coturn تخصیص allocate/permission دیده می‌شود (`docker logs institute-coturn`) | ☐ |

### نکات

- اگر هر دو دستگاه روی یک LAN باشند، ممکن است host/srflx کافی باشد و TURN استفاده نشود — برای این تست **عمداً دو شبکه** بخواهید.
- STUN عمومی (Google) فقط برای discovery است؛ relay واقعی از coturn شماست.
- TLS TURN (`turns:`) و credential چرخش‌پذیر کوتاه‌عمر خارج از scope این فاز است (بعداً در صورت نیاز).

## تأیید سریع کد (بدون NAT میدانی)

```powershell
# از ریشهٔ ریپو
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter TurnConfigTests
```

امضای میدانی دو شبکه روی staging در جدول بالا؛ تا وقتی VPS آماده نیست در `USER_TODO.md` می‌ماند.

## Out of scope (P069)

- ICE restart / reconnect UX → **P070**
- mute / kick → **P071+**
- SFU / LiveKit / Agora — LiveKit اکنون پشت `Media__Provider=livekit` آماده است و TURN خودش را دارد؛ coturn فقط برای مسیر legacy می‌ماند. ← [docs/architecture/livekit-architecture.md](docs/architecture/livekit-architecture.md)
- `turns:` (TLS) اجباری
