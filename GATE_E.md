# Gate E — Classroom production hardening (W4)

> **تاریخ:** 2026-08-15  
> **امضای automated ops:** 2026-08-15  
> **فاز:** P084  
> **Dep:** P083  
> **محدوده:** TURN · Reconnect · Mute/Kick/Lock · Join ≥ 95% داخلی  
> **فرض:** آموزشگاه کوچک / تک‌tenant / سقف ۱۰ / **بدون SFU**

## نتیجهٔ کد (این امضا)

| معیار Gate E (ROADMAP §8) | وضعیت | شواهد |
|---------------------------|--------|--------|
| TURN | Done | `ice-servers` STUN+TURN در `GateEIntegrationTests` + `TurnConfigTests` / compose coturn |
| Reconnect | Done (hub proxy) | leave → rejoin همان session در `P084_Turn_present_and_hub_rejoin_after_leave`؛ ICE UX = P070 |
| Mute / Kick / Lock | Done | `P084_Mute_one_and_kick_lock_controls_apply` (+ P071/P072) |
| Join ≥ 95% تست داخلی | Done | `P084_Join_success_rate_at_least_95_percent_internal` — ۲۰ attempt |
| Build BE | Done | suite + `scripts/gate-ops-verify.ps1` |

## گزارش Join (automated — 2026-08-15)

| متریک | مقدار |
|--------|--------|
| Session attempts | **20** |
| Min required | **≥ 95%** |
| Gate E assertion | `rate >= 95` در `GateEIntegrationTests` |
| پیش‌نیاز P083 | `FIELD_P083.md` — ۲۰/۲۰ گزارش Join |

خط CI: `P084_GATE_E_JOIN_REPORT {…}`.

## امضای ops (2026-08-15 — automated)

| ردیف | وضعیت | شواهد |
|------|--------|--------|
| Mute one اعمال می‌شود | Done | Gate E + `MuteControlTests` |
| Kick + UnlockJoin | Done | Gate E + `KickLockTests` |
| Join داخلی ≥ 95% | Done | Gate E (۲۰ session) |
| TURN در API | Done | ice-servers |
| Hub rejoin پس از leave | Done | Gate E |
| دو شبکه NAT واقعی AV | **Pre-deploy** | `TURN.md` + `USER_TODO.md` §8 |
| تصمیم mesh vs SFU (۱۲ ماه) | **کتبی زیر** | mesh کافی؛ SFU RFP الان نه |

### تصمیم Gate E — mesh تا ۱۲ ماه؟

**حکم:** برای مقیاس فعلی (≤۱۰ نفر، تک‌tenant) **mesh + TURN کافی است**. RFP برای SFU/LiveKit/Agora **الان باز نمی‌شود** مگر Join میدانی پشت NAT دو شبکه زیر ۹۰٪ بماند یا ظرفیت محصولی >۱۰ تصویب شود.

## فرمان‌های تأیید سریع

```powershell
# از ریشهٔ ریپو
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateEIntegrationTests

# یا همراه Gateهای قبلی
./scripts/gate-ops-verify.ps1
```

### مرز با فازهای بعد

| این فاز (P084) | بعدی |
|----------------|------|
| Gate E امضا | P085 AuditLog · P098 پایلوت |
| بدون SFU | تصمیم SFU فقط با حکم کتبی تازه |
| بدون P079 occurrence | همچنان Not started در صف جدا |
