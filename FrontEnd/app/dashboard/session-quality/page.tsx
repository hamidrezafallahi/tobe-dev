"use client";

import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Chips, Empty, ErrorNote, Icon, Kpi, LoadingCards, PageHead, Pill, SearchBox, Switch, type Tone } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { toLatinDigits } from "@lib/fa";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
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
const SEV: Record<Sev, [MessageKey, Tone]> = { good: ["sq.sev.good", "ok"], fair: ["sq.sev.fair", "warn"], poor: ["sq.sev.poor", "bad"] };
type L = ReturnType<typeof useI18n>;

/** good: loss < 2% and RTT < 250ms · fair: loss < 8% and RTT < 500ms · otherwise poor (unknown RTT only judges loss). */
function sevOf(s: Sample): Sev {
  const rtt = s.rttMs ?? 0;
  if (s.packetLossPercent < 2 && rtt < 250) return "good";
  if (s.packetLossPercent < 8 && rtt < 500) return "fair";
  return "poor";
}
const linkKey = (s: Sample) => `${s.sessionId}:${s.reporterUserId}:${s.peerConnectionId}`;
const lossFa = (L: L, n: number, places = 2) => (L.locale === "fa" ? `${L.num(n.toFixed(places))}٪` : `${n.toFixed(places)}%`);
function clockFa(L: L, value: string | number) {
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return String(value);
  const p = (n: number) => String(n).padStart(2, "0");
  return L.digits(`${p(d.getHours())}:${p(d.getMinutes())}:${p(d.getSeconds())}`);
}
function percentile(values: number[], q: number) {
  if (!values.length) return null;
  const s = [...values].sort((a, b) => a - b);
  return s[Math.min(s.length - 1, Math.max(0, Math.ceil(q * s.length) - 1))];
}

/** Developer tool: recent WebRTC packet-loss proxy samples from live classes (server memory, reported every 5 s). */
export default function SessionQualityPage() {
  const L = useI18n();
  const { t, num, grp, pct, fmtFullDate, relDay } = L;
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
    const timer = window.setInterval(() => {
      if (document.visibilityState === "visible") void refetch();
    }, 5000);
    return () => window.clearInterval(timer);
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
  const userName = (id: number) => names.get(id) ?? t("sq.userN", { id });
  const sessionName = (id: number) => titles.get(id) ?? t("sq.sessionN", { id });

  const scoped = samples.filter((s) => {
    const term = toLatinDigits(q.trim()).toLowerCase();
    if (!term) return true;
    return [s.reporterUserId, s.peerUserId].some((id) => String(id) === term || userName(id).toLowerCase().includes(term)) || s.peerConnectionId.toLowerCase().includes(term);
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
    <DashShell title={t("sq.title")}>
      <PageHead
        title={t("sq.title")}
        sub={t("sq.sub")}
        actions={
          dev ? (
            <button type="button" className="btn sec" disabled={!url || isFetching} onClick={() => void refetch()}>
              <Icon name="rotate" size="s" />
              {t("sq.refresh")}
            </button>
          ) : null
        }
      />
      {!authReady ? (
        <LoadingCards n={3} />
      ) : !dev ? (
        <Empty icon="lock" title={t("sq.devOnly")} />
      ) : !qsRead || isLoading ? (
        <LoadingCards n={3} />
      ) : error ? (
        <ErrorNote text={error} onRetry={() => void refetch()} />
      ) : (
        <>
          <div className="toolbar">
            <SearchBox value={q} onChange={setQ} placeholder={t("sq.search")} className="search" />
            <label className="inpw" style={{ width: 260, maxWidth: "100%" }}>
              <span className="sr-only">{t("sq.session")}</span>
              <select className="inp" value={sessionId} onChange={(e) => setSessionId(e.target.value)}>
                <option value="">{t("sq.allSessions")}</option>
                {sessionOptions.map((id) => (
                  <option key={id} value={id}>
                    {titles.has(id) ? `${titles.get(id)} · #${num(id)}` : t("sq.sessionN", { id })}
                  </option>
                ))}
              </select>
            </label>
            <label className="inpw" style={{ width: 180, maxWidth: "100%" }}>
              <span className="sr-only">{t("sq.samples")}</span>
              <select className="inp" value={take} onChange={(e) => setTake(Number(e.target.value))}>
                {TAKES.map((n) => (
                  <option key={n} value={n}>
                    {t("sq.recentN", { count: n })}
                  </option>
                ))}
              </select>
            </label>
            <span className="flex items-center gap-2 sm m6">
              {t("sq.auto")}
              <Switch on={auto} onChange={setAuto} label={t("sq.autoLabel")} />
            </span>
          </div>

          {samples.length === 0 ? (
            <Empty
              icon="signal"
              title={sessionId ? t("sq.noneForSession") : t("sq.none")}
              text={t("sq.noneText")}
              action={
                sessionId ? (
                  <button type="button" className="btn sec sm" onClick={() => setSessionId("")}>
                    {t("sq.showAll")}
                  </button>
                ) : undefined
              }
            />
          ) : (
            <>
              <div className="grid grid-cols-2 gap-3 sm:gap-5 desktop:grid-cols-4">
                <Kpi label={t("sq.kpiSessions")} value={num(sessionCount)} delta={t("sq.kpiSessionsDelta", { samples: scoped.length, links: links.length })} icon="video" tone="navy" />
                <Kpi
                  label={t("sq.kpiLoss")}
                  value={lossFa(L, avgLoss, 1)}
                  delta={worst ? t("sq.kpiLossDelta", { max: lossFa(L, worst.packetLossPercent, 1), user: userName(worst.reporterUserId) }) : undefined}
                  deltaTone={worst && worst.packetLossPercent >= 8 ? "dn" : undefined}
                  icon="signal"
                  tone={avgLoss >= 2 ? "warn" : "ok"}
                />
                <Kpi
                  label={t("sq.kpiRtt")}
                  value={
                    p95 === null ? (
                      "—"
                    ) : (
                      <>
                        {num(Math.round(p95))} <small>{t("sq.ms")}</small>
                      </>
                    )
                  }
                  delta={p50 === null ? t("sq.noRtt") : t("sq.median", { value: Math.round(p50) })}
                  icon="timer"
                  tone={p95 !== null && p95 >= 500 ? "bad" : p95 !== null && p95 >= 250 ? "warn" : ""}
                />
                <Kpi
                  label={t("sq.kpiPoor")}
                  value={pct(links.length ? (poorLinks / links.length) * 100 : 0)}
                  delta={t("sq.kpiPoorDelta", { poor: poorLinks, links: links.length })}
                  deltaTone={poorLinks ? "dn" : undefined}
                  icon="wifi"
                  tone={poorLinks ? "bad" : "ok"}
                />
              </div>

              {buckets.length > 1 ? <LossChart buckets={buckets} /> : null}

              <div className="flex flex-col gap-2">
                <Chips<SevFilter>
                  items={[
                    { value: "all", label: t("sq.all"), count: scoped.length },
                    { value: "good", label: t(SEV.good[0]), count: sevCount("good") },
                    { value: "fair", label: t(SEV.fair[0]), count: sevCount("fair") },
                    { value: "poor", label: t(SEV.poor[0]), count: sevCount("poor") },
                  ]}
                  value={sev}
                  onChange={setSev}
                  scroll
                  label={t("sq.quality")}
                />
                <p className="xs mut">
                  {t("sq.legend")}
                </p>
              </div>

              <DataTable
                rows={rows}
                rowKey={(s, i) => `${s.atUtc}-${s.peerConnectionId}-${s.reporterUserId}-${i}`}
                caption={t("sq.caption")}
                empty={<Empty icon="filter" title={t("sq.emptyFilter")} />}
                columns={[
                  {
                    header: t("sq.colLink"),
                    cell: (s) => (
                      <span className="flex items-center gap-2">
                        <Av name={userName(s.reporterUserId)} size="s" />
                        <span className="flex flex-col gap-3" style={{ gap: 0, minWidth: 0 }}>
                          <b className="sm">{userName(s.reporterUserId)}</b>
                          <span className="xs mut">{t("sq.from", { name: userName(s.peerUserId) })}</span>
                        </span>
                      </span>
                    ),
                  },
                  {
                    header: t("sq.colTime"),
                    cell: (s) => (
                      <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                        <span className="tabular-nums xs">{clockFa(L, s.atUtc)}</span>
                        <span className="xs faint">{relDay(s.atUtc)}</span>
                      </span>
                    ),
                  },
                  {
                    header: t("sq.colSession"),
                    cell: (s) => (
                      <button type="button" className="lnk xs" style={{ textAlign: "start" }} onClick={() => setSessionId(String(s.sessionId))} title={t("sq.onlyThis")} aria-label={t("sq.onlyThisLabel", { name: sessionName(s.sessionId) })}>
                        {sessionName(s.sessionId)}
                        {titles.has(s.sessionId) ? <span className="faint"> #{num(s.sessionId)}</span> : null}
                      </button>
                    ),
                  },
                  {
                    header: "packet loss",
                    end: true,
                    cell: (s) => {
                      const v = s.packetLossPercent;
                      return (
                        <b className="tabular-nums" style={{ color: v >= 8 ? "var(--bad)" : v >= 2 ? "var(--warn)" : undefined }}>
                          {lossFa(L, v)}
                        </b>
                      );
                    },
                  },
                  { header: t("sq.colLost"), end: true, cell: (s) => <span className="tabular-nums xs">{grp(s.packetsLost)} / {grp(s.packetsReceived)}</span> },
                  { header: t("sq.colRtt"), end: true, cell: (s) => <span className="tabular-nums">{s.rttMs === null || s.rttMs === undefined ? "—" : num(s.rttMs.toFixed(1))}</span> },
                  {
                    header: t("sq.quality"),
                    cell: (s) => {
                      const [label, tone] = SEV[sevOf(s)];
                      return (
                        <Pill tone={tone} dot>
                          {t(label)}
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
                        {t("sq.details")}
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
        title={t("sq.detailTitle")}
        sub={detail ? t("sq.detailSub", { reporter: userName(detail.reporterUserId), peer: userName(detail.peerUserId) }) : undefined}
        footer={
          <>
            {detail ? (
              <button
                type="button"
                className="btn sec min-w-0 flex-1"
                onClick={() => {
                  setSessionId(String(detail.sessionId));
                  setDetail(null);
                }}
              >
                <Icon name="filter" size="s" />
                {t("sq.onlyThis")}
              </button>
            ) : null}
            <button type="button" className="btn pri min-w-0 flex-1" onClick={() => setDetail(null)}>
              {t("sq.close")}
            </button>
          </>
        }
      >
        {detail ? (
          <div className="flex flex-col gap-6">
            <div className="flex items-center gap-2 flex-wrap">
              <Pill tone={SEV[sevOf(detail)][1]} dot>
                {t(SEV[sevOf(detail)][0])}
              </Pill>
              <span className="sm">
                {fmtFullDate(detail.atUtc)} · <span className="tabular-nums">{clockFa(L, detail.atUtc)}</span>
              </span>
            </div>
            <dl className="kv">
              <dt>{t("sq.session")}</dt>
              <dd>
                {sessionName(detail.sessionId)} <span className="faint tabular-nums">#{num(detail.sessionId)}</span>
              </dd>
              <dt>{t("sq.reporter")}</dt>
              <dd>
                {userName(detail.reporterUserId)} <span className="faint tabular-nums">#{num(detail.reporterUserId)}</span>
              </dd>
              <dt>{t("sq.peer")}</dt>
              <dd>
                {userName(detail.peerUserId)} <span className="faint tabular-nums">#{num(detail.peerUserId)}</span>
              </dd>
              <dt>{t("sq.connId")}</dt>
              <dd>
                <code className="font-(family-name:--fm) xs ltr" style={{ wordBreak: "break-all", userSelect: "all" }}>
                  {detail.peerConnectionId}
                </code>
              </dd>
              <dt>packet loss</dt>
              <dd className="tabular-nums">{lossFa(L, detail.packetLossPercent)}</dd>
              <dt>{t("sq.packets")}</dt>
              <dd className="tabular-nums">
                {t("sq.lostOf", { lost: grp(detail.packetsLost), total: grp(detail.packetsLost + detail.packetsReceived) })}
              </dd>
              <dt>RTT</dt>
              <dd className="tabular-nums">{detail.rttMs === null || detail.rttMs === undefined ? t("sq.notReported") : t("sq.msValue", { value: num(detail.rttMs.toFixed(1)) })}</dd>
            </dl>
            <section className="flex flex-col gap-2">
              <b className="h4">{t("sq.linkHistory")}</b>
              {linkHistory.length ? (
                <div className="flex flex-col gap-1">
                  {linkHistory.map((s, i) => {
                    const [label, tone] = SEV[sevOf(s)];
                    return (
                      <div key={`${s.atUtc}-${i}`} className="flex items-center gap-2 flex-wrap well" style={{ padding: "8px 12px" }}>
                        <span className="tabular-nums xs">{clockFa(L, s.atUtc)}</span>
                        <b className="tabular-nums sm">{lossFa(L, s.packetLossPercent)}</b>
                        <span className="xs mut tabular-nums">{s.rttMs === null || s.rttMs === undefined ? "RTT —" : `RTT ${num(Math.round(s.rttMs))}`}</span>
                        <span className="ms-auto">
                          <Pill tone={tone}>{t(label)}</Pill>
                        </span>
                      </div>
                    );
                  })}
                </div>
              ) : (
                <p className="xs mut">{t("sq.noHistory")}</p>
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
  const L = useI18n();
  const { t, num } = L;
  const W = 640;
  const H = 180;
  const top = Math.max(10, Math.ceil(Math.max(...buckets.map((b) => b.avg)) / 2) * 2);
  const y = (v: number) => H - (Math.min(v, top) / top) * H;
  const x = (i: number) => (i / (buckets.length - 1)) * W;
  const poly = buckets.map((b, i) => `${x(i).toFixed(1)},${y(b.avg).toFixed(1)}`).join(" ");
  const peaks = buckets.map((b, i) => ({ i, b })).filter(({ b }) => b.avg >= 8);
  const avgAll = buckets.reduce((n, b) => n + b.avg, 0) / buckets.length;

  return (
    <section className="card flex flex-col gap-4">
      <div className="flex items-center justify-between flex-wrap gap-2">
        <b className="h3">{t("sq.chartTitle")}</b>
        <span className="xs mut">{t("sq.chartSub", { count: buckets.length })}</span>
      </div>
      <div style={{ display: "grid", gridTemplateColumns: "40px minmax(0,1fr)", gap: 8 }}>
        <div style={{ position: "relative", height: H }} className="xs faint" aria-hidden="true">
          {[0, top / 2, top].map((tick) => (
            <span key={tick} style={{ position: "absolute", insetInlineEnd: 0, bottom: (tick / top) * H - 8 }}>
              {L.pct(tick)}
            </span>
          ))}
        </div>
        <div style={{ position: "relative", height: H, direction: "ltr" }}>
          <svg
            viewBox={`0 0 ${W} ${H}`}
            preserveAspectRatio="none"
            style={{ width: "100%", height: H, display: "block" }}
            role="img"
            aria-label={t("sq.chartLabel", { avg: lossFa(L, avgAll, 1), count: buckets.length, peaks: peaks.length ? t("sq.chartPeaks", { count: num(peaks.length) }) : "" })}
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
        <div className="flex items-center gap-3 justify-between xs faint" style={{ direction: "ltr" }}>
          <span className="tabular-nums">{clockFa(L, buckets[0].t)}</span>
          <span className="tabular-nums">{clockFa(L, buckets[buckets.length - 1].t)}</span>
        </div>
      </div>
      <div className="flex items-center flex-wrap gap-4 xs mut">
        <span className="flex items-center gap-2">
          <span style={{ width: 16, borderTop: "2.5px solid var(--teal)" }} aria-hidden="true" />
          {t("sq.avgLoss")}
        </span>
        <span className="flex items-center gap-2">
          <span style={{ width: 16, borderTop: "2px dashed var(--warn)" }} aria-hidden="true" />
          {t("sq.fairLine")}
        </span>
        <span className="flex items-center gap-2">
          <span style={{ width: 16, borderTop: "2px dashed var(--bad)" }} aria-hidden="true" />
          {t("sq.poorLine")}
        </span>
      </div>
    </section>
  );
}
