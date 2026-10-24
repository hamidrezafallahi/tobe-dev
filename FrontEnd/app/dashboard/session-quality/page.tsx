"use client";

import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Chips, Empty, ErrorNote, Icon, Kpi, LoadingCards, PageHead, Pill, SearchBox, Switch, type Tone } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { fa, faT, fullDateFa, grp, pct, relDayFa, toLatinDigits } from "@lib/fa";
import { useApi } from "@lib/useApi";
import { hasDeveloperAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";
import { useAuthReady } from "@store/provider";

/** SessionQualitySampleDto (newest first from the server's in-memory ring). */
type Sample = {
  atUtc: string;
  sessionId: number;
  reporterUserId: number;
  peerConnectionId: string;
  peerUserId: number;
  packetLossPercent: number;
  packetsLost: number;
  packetsReceived: number;
  rttMs: number | null;
};
type SamplesRes = { samples: Sample[] };
type UserLite = { id: number; fullName: string };
type LiveLite = { id: number; classTitle: string };
type Sev = "good" | "fair" | "poor";
type SevFilter = "all" | Sev;

const TAKES = [80, 200, 500] as const;
const SEV: Record<Sev, [string, Tone]> = { good: ["خوب", "ok"], fair: ["متوسط", "warn"], poor: ["ضعیف", "bad"] };

/** good: loss < 2% and RTT < 250ms · fair: loss < 8% and RTT < 500ms · otherwise poor (unknown RTT only judges loss). */
function sevOf(s: Sample): Sev {
  const rtt = s.rttMs ?? 0;
  if (s.packetLossPercent < 2 && rtt < 250) return "good";
  if (s.packetLossPercent < 8 && rtt < 500) return "fair";
  return "poor";
}
const linkKey = (s: Sample) => `${s.sessionId}:${s.reporterUserId}:${s.peerConnectionId}`;
const lossFa = (n: number, digits = 2) => `${fa(n.toFixed(digits))}٪`;
function clockFa(value: string | number) {
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return String(value);
  const p = (n: number) => String(n).padStart(2, "0");
  return faT(`${p(d.getHours())}:${p(d.getMinutes())}:${p(d.getSeconds())}`);
}
function percentile(values: number[], q: number) {
  if (!values.length) return null;
  const s = [...values].sort((a, b) => a - b);
  return s[Math.min(s.length - 1, Math.max(0, Math.ceil(q * s.length) - 1))];
}

/** Developer tool: recent WebRTC packet-loss proxy samples from live classes (server memory, reported every 5 s). */
export default function SessionQualityPage() {
  const authReady = useAuthReady();
  const role = useAppSelector((s) => s.auth.role);
  const dev = hasDeveloperAccess(role);
  // The ?sessionId= deep link is read once on mount; fetching waits for it so the first request is already filtered.
  const [qsRead, setQsRead] = useState(false);
  const [take, setTake] = useState<number>(80);
  const [sessionId, setSessionId] = useState("");
  const [sev, setSev] = useState<SevFilter>("all");
  const [q, setQ] = useState("");
  const [auto, setAuto] = useState(false);
  const [detail, setDetail] = useState<Sample | null>(null);
  const [seen, setSeen] = useState<number[]>([]);

  const url = dev && qsRead ? `LiveSessions/quality-samples?take=${take}${sessionId ? `&sessionId=${sessionId}` : ""}` : null;
  const { data, isLoading, isFetching, error, refetch } = useApi<SamplesRes>(url, { id: "session-quality" });
  const users = useApi<UserLite[]>(dev ? "Users" : null, { id: "users-all" });
  const live = useApi<LiveLite[]>(dev ? "LiveSessions/active" : null, { id: "live-active" });

  useEffect(() => {
    const sid = new URLSearchParams(window.location.search).get("sessionId");
    if (sid && /^\d+$/.test(sid)) setSessionId(sid);
    setQsRead(true);
  }, []);
  useEffect(() => {
    if (!auto || !url) return;
    // Skip ticks while the tab is hidden; the next visible tick catches up.
    const t = window.setInterval(() => {
      if (document.visibilityState === "visible") void refetch();
    }, 5000);
    return () => window.clearInterval(t);
  }, [auto, url, refetch]);

  const samples = useMemo(() => (Array.isArray(data?.samples) ? data.samples : []), [data]);
  useEffect(() => {
    if (!samples.length) return;
    setSeen((prev) => {
      const next = new Set(prev);
      samples.forEach((s) => next.add(s.sessionId));
      return next.size === prev.length ? prev : [...next].sort((a, b) => b - a);
    });
  }, [samples]);

  const names = useMemo(() => new Map((users.data ?? []).map((u) => [u.id, u.fullName])), [users.data]);
  const titles = useMemo(() => new Map((live.data ?? []).map((s) => [s.id, s.classTitle])), [live.data]);
  const userName = (id: number) => names.get(id) ?? `کاربر #${fa(id)}`;
  const sessionName = (id: number) => titles.get(id) ?? `جلسه #${fa(id)}`;

  const scoped = samples.filter((s) => {
    const t = toLatinDigits(q.trim()).toLowerCase();
    if (!t) return true;
    return [s.reporterUserId, s.peerUserId].some((id) => String(id) === t || userName(id).toLowerCase().includes(t)) || s.peerConnectionId.toLowerCase().includes(t);
  });
  const rows = scoped.filter((s) => sev === "all" || sevOf(s) === sev);
  const sevCount = (v: Sev) => scoped.filter((s) => sevOf(s) === v).length;

  // KPIs over the scoped samples (session + search), not the severity filter.
  const sessionCount = new Set(scoped.map((s) => s.sessionId)).size;
  const latestByLink = new Map<string, Sample>();
  scoped.forEach((s) => {
    if (!latestByLink.has(linkKey(s))) latestByLink.set(linkKey(s), s);
  });
  const links = [...latestByLink.values()];
  const poorLinks = links.filter((s) => sevOf(s) === "poor").length;
  const avgLoss = scoped.length ? scoped.reduce((n, s) => n + s.packetLossPercent, 0) / scoped.length : 0;
  const worst = scoped.reduce<Sample | null>((m, s) => (!m || s.packetLossPercent > m.packetLossPercent ? s : m), null);
  const rtts = scoped.map((s) => s.rttMs).filter((r): r is number => r !== null && r !== undefined);
  const p95 = percentile(rtts, 0.95);
  const p50 = percentile(rtts, 0.5);

  // Chart: average loss per 5-second bucket, oldest → newest.
  const bucketMap = new Map<number, { t: number; sum: number; n: number }>();
  scoped.forEach((s) => {
    const t = new Date(s.atUtc).getTime();
    if (Number.isNaN(t)) return;
    const k = Math.floor(t / 5000);
    const b = bucketMap.get(k) ?? { t, sum: 0, n: 0 };
    b.sum += s.packetLossPercent;
    b.n += 1;
    b.t = Math.min(b.t, t);
    bucketMap.set(k, b);
  });
  const buckets = [...bucketMap.entries()].sort((a, b) => a[0] - b[0]).map(([, b]) => ({ t: b.t, avg: b.sum / b.n }));

  const linkHistory = detail ? samples.filter((s) => linkKey(s) === linkKey(detail)).slice(0, 12) : [];
  const sessionOptions = [...new Set([...seen, ...(live.data ?? []).map((s) => s.id), ...(sessionId ? [Number(sessionId)] : [])])].sort((a, b) => b - a);

  return (
    <DashShell title="کیفیت جلسه">
      <PageHead
        title="کیفیت جلسه"
        sub="نمونه‌های اخیر packet-loss proxy از کلاس زنده (حافظهٔ سرور) · هر ۵ ثانیه"
        actions={
          dev ? (
            <button type="button" className="btn sec" disabled={!url || isFetching} onClick={() => void refetch()}>
              <Icon name="rotate" size="s" />
              تازه‌سازی
            </button>
          ) : null
        }
      />
      {!authReady ? (
        <LoadingCards n={3} />
      ) : !dev ? (
        <Empty icon="lock" title="فقط توسعه‌دهنده به این ابزار دسترسی دارد" />
      ) : !qsRead || isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote text="دریافت نمونه‌ها ممکن نشد." onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder="نام یا شناسهٔ کاربر، شناسهٔ اتصال" className="search" />
            <label className="inpw" style={{ width: 260, maxWidth: "100%" }}>
              <span className="sr">جلسه</span>
              <select className="inp" value={sessionId} onChange={(e) => setSessionId(e.target.value)}>
                <option value="">همهٔ جلسه‌ها</option>
                {sessionOptions.map((id) => (
                  <option key={id} value={id}>
                    {titles.has(id) ? `${titles.get(id)} · #${fa(id)}` : `جلسه #${fa(id)}`}
                  </option>
                ))}
              </select>
            </label>
            <label className="inpw" style={{ width: 180, maxWidth: "100%" }}>
              <span className="sr">تعداد نمونه</span>
              <select className="inp" value={take} onChange={(e) => setTake(Number(e.target.value))}>
                {TAKES.map((n) => (
                  <option key={n} value={n}>
                    {fa(n)} نمونهٔ اخیر
                  </option>
                ))}
              </select>
            </label>
            <span className="row gap-s sm m6">
              خودکار هر ۵ ثانیه
              <Switch on={auto} onChange={setAuto} label="تازه‌سازی خودکار هر ۵ ثانیه" />
            </span>
          </div>

          {samples.length === 0 ? (
            <Empty
              icon="signal"
              title={sessionId ? "برای این جلسه نمونه‌ای ثبت نشده" : "هنوز نمونه‌ای ثبت نشده"}
              text="پس از ورود به کلاس زنده، هر لینک هر ۵ ثانیه گزارش می‌شود. نمونه‌ها در حافظهٔ سرور نگه داشته می‌شوند و با ری‌استارت API پاک می‌شوند."
              action={
                sessionId ? (
                  <button type="button" className="btn sec sm" onClick={() => setSessionId("")}>
                    نمایش همهٔ جلسه‌ها
                  </button>
                ) : undefined
              }
            />
          ) : (
            <>
              <div className="g" style={{ ["--c" as string]: 4, ["--ct" as string]: 2, ["--cm" as string]: 2 }}>
                <Kpi label="جلسه‌های نمونه‌برداری‌شده" value={fa(sessionCount)} delta={`${fa(scoped.length)} نمونه · ${fa(links.length)} لینک`} icon="video" tone="navy" />
                <Kpi
                  label="میانگین packet loss"
                  value={lossFa(avgLoss, 1)}
                  delta={worst ? `بیشینه ${lossFa(worst.packetLossPercent, 1)} · ${userName(worst.reporterUserId)}` : undefined}
                  deltaTone={worst && worst.packetLossPercent >= 8 ? "dn" : undefined}
                  icon="signal"
                  tone={avgLoss >= 2 ? "warn" : "ok"}
                />
                <Kpi
                  label="RTT صدک ۹۵"
                  value={
                    p95 === null ? (
                      "—"
                    ) : (
                      <>
                        {fa(Math.round(p95))} <small>میلی‌ثانیه</small>
                      </>
                    )
                  }
                  delta={p50 === null ? "RTT گزارش نشده" : `میانه ${fa(Math.round(p50))} میلی‌ثانیه`}
                  icon="timer"
                  tone={p95 !== null && p95 >= 500 ? "bad" : p95 !== null && p95 >= 250 ? "warn" : ""}
                />
                <Kpi
                  label="لینک‌های ضعیف"
                  value={pct(links.length ? (poorLinks / links.length) * 100 : 0)}
                  delta={`${fa(poorLinks)} از ${fa(links.length)} لینک · آخرین نمونه`}
                  deltaTone={poorLinks ? "dn" : undefined}
                  icon="wifi"
                  tone={poorLinks ? "bad" : "ok"}
                />
              </div>

              {buckets.length > 1 ? <LossChart buckets={buckets} /> : null}

              <div className="col gap-s">
                <Chips<SevFilter>
                  items={[
                    { value: "all", label: "همه", count: scoped.length },
                    { value: "good", label: SEV.good[0], count: sevCount("good") },
                    { value: "fair", label: SEV.fair[0], count: sevCount("fair") },
                    { value: "poor", label: SEV.poor[0], count: sevCount("poor") },
                  ]}
                  value={sev}
                  onChange={setSev}
                  scroll
                  label="کیفیت"
                />
                <p className="xs mut">
                  خوب: packet loss زیر ۲٪ و RTT زیر ۲۵۰ میلی‌ثانیه · متوسط: زیر ۸٪ و زیر ۵۰۰ میلی‌ثانیه · بقیه ضعیف. نمونهٔ بدون RTT فقط با packet loss سنجیده می‌شود. packet loss هر نمونه از تفاوت دو گزارش پشت‌سرهم حساب می‌شود، ولی شمار بسته‌ها تجمعی است.
                </p>
              </div>

              <DataTable
                rows={rows}
                rowKey={(s, i) => `${s.atUtc}-${s.peerConnectionId}-${s.reporterUserId}-${i}`}
                caption="نمونه‌های کیفیت لینک"
                empty={<Empty icon="filter" title="نمونه‌ای با این فیلتر نیست" />}
                columns={[
                  {
                    header: "لینک",
                    cell: (s) => (
                      <span className="row gap-s">
                        <Av name={userName(s.reporterUserId)} size="s" />
                        <span className="col" style={{ gap: 0, minWidth: 0 }}>
                          <b className="sm">{userName(s.reporterUserId)}</b>
                          <span className="xs mut">از {userName(s.peerUserId)}</span>
                        </span>
                      </span>
                    ),
                  },
                  {
                    header: "زمان",
                    cell: (s) => (
                      <span className="col" style={{ gap: 0 }}>
                        <span className="num xs">{clockFa(s.atUtc)}</span>
                        <span className="xs faint">{relDayFa(s.atUtc)}</span>
                      </span>
                    ),
                  },
                  {
                    header: "جلسه",
                    cell: (s) => (
                      <button type="button" className="lnk xs" style={{ textAlign: "start" }} onClick={() => setSessionId(String(s.sessionId))} title="فقط همین جلسه" aria-label={`${sessionName(s.sessionId)}، فقط همین جلسه`}>
                        {sessionName(s.sessionId)}
                        {titles.has(s.sessionId) ? <span className="faint"> #{fa(s.sessionId)}</span> : null}
                      </button>
                    ),
                  },
                  {
                    header: "packet loss",
                    end: true,
                    cell: (s) => {
                      const v = s.packetLossPercent;
                      return (
                        <b className="num" style={{ color: v >= 8 ? "var(--bad)" : v >= 2 ? "var(--warn)" : undefined }}>
                          {lossFa(v)}
                        </b>
                      );
                    },
                  },
                  { header: "گم‌شده / دریافتی (تجمعی)", end: true, cell: (s) => <span className="num xs">{grp(s.packetsLost)} / {grp(s.packetsReceived)}</span> },
                  { header: "RTT (میلی‌ثانیه)", end: true, cell: (s) => <span className="num">{s.rttMs === null || s.rttMs === undefined ? "—" : fa(s.rttMs.toFixed(1))}</span> },
                  {
                    header: "کیفیت",
                    cell: (s) => {
                      const [label, tone] = SEV[sevOf(s)];
                      return (
                        <Pill tone={tone} dot>
                          {label}
                        </Pill>
                      );
                    },
                  },
                  {
                    header: "",
                    end: true,
                    cell: (s) => (
                      <button type="button" className="btn ghost xs" onClick={() => setDetail(s)}>
                        <Icon name="eye" size="s" />
                        جزئیات
                      </button>
                    ),
                  },
                ]}
              />
            </>
          )}
        </>
      )}

      <Drawer
        open={detail !== null}
        onClose={() => setDetail(null)}
        title="جزئیات نمونه"
        sub={detail ? `${userName(detail.reporterUserId)} از ${userName(detail.peerUserId)}` : undefined}
        footer={
          <>
            {detail ? (
              <button
                type="button"
                className="btn sec grow"
                onClick={() => {
                  setSessionId(String(detail.sessionId));
                  setDetail(null);
                }}
              >
                <Icon name="filter" size="s" />
                فقط همین جلسه
              </button>
            ) : null}
            <button type="button" className="btn pri grow" onClick={() => setDetail(null)}>
              بستن
            </button>
          </>
        }
      >
        {detail ? (
          <div className="col gap-l">
            <div className="row gap-s wrap-r">
              <Pill tone={SEV[sevOf(detail)][1]} dot>
                {SEV[sevOf(detail)][0]}
              </Pill>
              <span className="sm">
                {fullDateFa(detail.atUtc)} · <span className="num">{clockFa(detail.atUtc)}</span>
              </span>
            </div>
            <dl className="kv">
              <dt>جلسه</dt>
              <dd>
                {sessionName(detail.sessionId)} <span className="faint num">#{fa(detail.sessionId)}</span>
              </dd>
              <dt>گزارش‌دهنده</dt>
              <dd>
                {userName(detail.reporterUserId)} <span className="faint num">#{fa(detail.reporterUserId)}</span>
              </dd>
              <dt>طرف مقابل</dt>
              <dd>
                {userName(detail.peerUserId)} <span className="faint num">#{fa(detail.peerUserId)}</span>
              </dd>
              <dt>شناسهٔ اتصال</dt>
              <dd>
                <code className="mono xs ltr" style={{ wordBreak: "break-all", userSelect: "all" }}>
                  {detail.peerConnectionId}
                </code>
              </dd>
              <dt>packet loss</dt>
              <dd className="num">{lossFa(detail.packetLossPercent)}</dd>
              <dt>بسته‌ها (تجمعی)</dt>
              <dd className="num">
                {grp(detail.packetsLost)} گم‌شده از {grp(detail.packetsLost + detail.packetsReceived)}
              </dd>
              <dt>RTT</dt>
              <dd className="num">{detail.rttMs === null || detail.rttMs === undefined ? "گزارش نشده" : `${fa(detail.rttMs.toFixed(1))} میلی‌ثانیه`}</dd>
            </dl>
            <section className="col gap-s">
              <b className="h4">نمونه‌های اخیر همین لینک</b>
              {linkHistory.length ? (
                <div className="col gap-xs">
                  {linkHistory.map((s, i) => {
                    const [label, tone] = SEV[sevOf(s)];
                    return (
                      <div key={`${s.atUtc}-${i}`} className="row gap-s wrap-r well" style={{ padding: "8px 12px" }}>
                        <span className="num xs">{clockFa(s.atUtc)}</span>
                        <b className="num sm">{lossFa(s.packetLossPercent)}</b>
                        <span className="xs mut num">{s.rttMs === null || s.rttMs === undefined ? "RTT —" : `RTT ${fa(Math.round(s.rttMs))}`}</span>
                        <span className="ms-auto">
                          <Pill tone={tone}>{label}</Pill>
                        </span>
                      </div>
                    );
                  })}
                </div>
              ) : (
                <p className="xs mut">نمونهٔ دیگری از این لینک در فهرست فعلی نیست.</p>
              )}
            </section>
          </div>
        ) : null}
      </Drawer>
    </DashShell>
  );
}

/** Average packet loss per 5-second bucket; band above the 8% "poor" threshold, dashed line at 2%. */
function LossChart({ buckets }: { buckets: Array<{ t: number; avg: number }> }) {
  const W = 640;
  const H = 180;
  const top = Math.max(10, Math.ceil(Math.max(...buckets.map((b) => b.avg)) / 2) * 2);
  const y = (v: number) => H - (Math.min(v, top) / top) * H;
  const x = (i: number) => (i / (buckets.length - 1)) * W;
  const poly = buckets.map((b, i) => `${x(i).toFixed(1)},${y(b.avg).toFixed(1)}`).join(" ");
  const peaks = buckets.map((b, i) => ({ i, b })).filter(({ b }) => b.avg >= 8);
  const avgAll = buckets.reduce((n, b) => n + b.avg, 0) / buckets.length;

  return (
    <section className="card col gap-m">
      <div className="row between wrap-r gap-s">
        <b className="h3">packet loss در طول زمان</b>
        <span className="xs mut">میانگین هر بازهٔ ۵ ثانیه‌ای · {fa(buckets.length)} بازه</span>
      </div>
      <div style={{ display: "grid", gridTemplateColumns: "40px minmax(0,1fr)", gap: 8 }}>
        <div style={{ position: "relative", height: H }} className="xs faint" aria-hidden="true">
          {[0, top / 2, top].map((t) => (
            <span key={t} style={{ position: "absolute", insetInlineEnd: 0, bottom: (t / top) * H - 8 }}>
              {fa(t)}٪
            </span>
          ))}
        </div>
        <div style={{ position: "relative", height: H, direction: "ltr" }}>
          <svg
            viewBox={`0 0 ${W} ${H}`}
            preserveAspectRatio="none"
            style={{ width: "100%", height: H, display: "block" }}
            role="img"
            aria-label={`نمودار packet loss: میانگین ${fa(avgAll.toFixed(1))}٪ در ${fa(buckets.length)} بازهٔ ۵ ثانیه‌ای${peaks.length ? `، ${fa(peaks.length)} بازه بالای ۸٪` : ""}`}
          >
            <rect x="0" y="0" width={W} height={y(8)} fill="var(--bad-1)" opacity=".6" />
            <line x1="0" x2={W} y1={y(8)} y2={y(8)} stroke="var(--bad)" strokeDasharray="4 4" strokeWidth="1" vectorEffect="non-scaling-stroke" />
            <line x1="0" x2={W} y1={y(2)} y2={y(2)} stroke="var(--warn)" strokeDasharray="2 4" strokeWidth="1" vectorEffect="non-scaling-stroke" />
            <line x1="0" x2={W} y1={H / 2} y2={H / 2} stroke="var(--line-2)" vectorEffect="non-scaling-stroke" />
            <polyline points={poly} fill="none" stroke="var(--teal)" strokeWidth="2.5" strokeLinejoin="round" vectorEffect="non-scaling-stroke" />
          </svg>
          {peaks.map(({ i, b }) => (
            <span
              key={i}
              aria-hidden="true"
              style={{
                position: "absolute",
                left: `${(i / (buckets.length - 1)) * 100}%`,
                top: `${(y(b.avg) / H) * 100}%`,
                width: 10,
                height: 10,
                borderRadius: "50%",
                background: "var(--bad)",
                translate: "-50% -50%",
              }}
            />
          ))}
        </div>
        <span aria-hidden="true" />
        <div className="row between xs faint" style={{ direction: "ltr" }}>
          <span className="num">{clockFa(buckets[0].t)}</span>
          <span className="num">{clockFa(buckets[buckets.length - 1].t)}</span>
        </div>
      </div>
      <div className="row wrap-r gap-m xs mut">
        <span className="row gap-s">
          <span style={{ width: 16, borderTop: "2.5px solid var(--teal)" }} aria-hidden="true" />
          میانگین packet loss
        </span>
        <span className="row gap-s">
          <span style={{ width: 16, borderTop: "2px dashed var(--warn)" }} aria-hidden="true" />
          مرز متوسط ۲٪
        </span>
        <span className="row gap-s">
          <span style={{ width: 16, borderTop: "2px dashed var(--bad)" }} aria-hidden="true" />
          مرز ضعیف ۸٪
        </span>
      </div>
    </section>
  );
}
