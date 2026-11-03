"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import AudioCard from "@components/site/AudioCard";
import { Empty, ErrorNote, Icon, LoadingCards, Lvl, Pill, SearchBox, Tabs } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import { libraryDownloadUrl, libraryPlayUrl } from "@models/index";
import { MEDIA_KEY, mediaKind, type LibraryCatalogItem } from "@models/redesign";

type Kind = "all" | ReturnType<typeof mediaKind>;
const ICON: Record<ReturnType<typeof mediaKind>, Parameters<typeof Icon>[0]["name"]> = {
  audio: "audio",
  pdf: "file",
  video: "play",
  doc: "file",
  sheet: "note",
};

export default function LibraryClient() {
  const { t, fmtDate, fileSize } = useI18n();
  const { data, isLoading, error, refetch } = useApi<LibraryCatalogItem[]>("Library/catalog", { id: "catalog" });
  const [kind, setKind] = useState<Kind>("all");
  const [q, setQ] = useState("");
  const [playing, setPlaying] = useState<number | null>(null);
  const items = useMemo(() => data ?? [], [data]);
  const counts = useMemo(() => {
    const c: Record<string, number> = { all: items.length };
    items.forEach((i) => {
      const k = mediaKind(i.mediaType);
      c[k] = (c[k] ?? 0) + 1;
    });
    return c;
  }, [items]);
  const term = q.trim().toLowerCase();
  const list = items.filter((i) => (kind === "all" || mediaKind(i.mediaType) === kind) && (!term || `${i.title} ${i.description ?? ""}`.toLowerCase().includes(term)));
  const tabs = (["all", "audio", "pdf", "video", "sheet", "doc"] as Kind[])
    .filter((k) => k === "all" || counts[k])
    .map((k) => ({ value: k, label: k === "all" ? t("libraryPage.all") : t(MEDIA_KEY[k as Exclude<Kind, "all">]), count: counts[k] ?? 0 }));

  return (
    <section className="sect s">
      <div className="wrap col gap-l">
        <div className="row between wrap-r gap-m">
          <div className="grow" style={{ minWidth: 0 }}>
            <Tabs items={tabs} value={kind} onChange={setKind} label={t("libraryPage.kind")} />
          </div>
          <SearchBox value={q} onChange={setQ} placeholder={t("libraryPage.search")} />
        </div>
        {isLoading ? (
          <LoadingCards n={3} />
        ) : error && error !== "network" ? (
          <ErrorNote onRetry={() => void refetch()} />
        ) : list.length === 0 ? (
          <Empty icon="folder" title={t("libraryPage.emptyT")} text={t("libraryPage.emptyS")} />
        ) : (
          <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            {list.map((i) => {
              const k = mediaKind(i.mediaType);
              const url = libraryDownloadUrl(i.id);
              // Audio and video play from the copy the server makes for every device.
              const playUrl = libraryPlayUrl(i.id);
              const meta = [t(MEDIA_KEY[k]), fileSize(i.sizeBytes)].filter(Boolean).join(" · ");
              return (
                <div key={i.id} className="card col gap-m">
                  <div className="row gap-m">
                    <span className={`ico ${k === "audio" ? "" : "navy"}`}>
                      <Icon name={ICON[k]} />
                    </span>
                    <div className="col grow" style={{ gap: 0, minWidth: 0 }}>
                      <b className={/[A-Za-z]/.test(i.title) && !/[؀-ۿ]/.test(i.title) ? "brk lat ltr" : "brk"} style={{ textAlign: "start" }}>
                        {i.title}
                      </b>
                      <span className="xs mut">{meta}</span>
                    </div>
                    <Lvl level={i.level} />
                  </div>
                  {i.description ? <p className="sm mut brk">{i.description}</p> : null}
                  {k === "audio" && i.canOpen && playing === i.id ? <AudioCard src={playUrl} autoPlay /> : null}
                  <div className="row between">
                    {i.canOpen ? (
                      <span className="xs mut">
                        {i.isPublic ? t("libraryPage.public") : t("libraryPage.classes", { names: i.classTitles.join(t("fmt.listSep")) || "—" })} · {fmtDate(i.createdAt, false)}
                      </span>
                    ) : (
                      <Pill tone="out" icon="lock">
                        {i.classTitles[0] ? t("libraryPage.onlyStudentsOf", { name: i.classTitles[0] }) : t("libraryPage.onlyStudents")}
                      </Pill>
                    )}
                    {!i.canOpen ? (
                      <Link className="lnk sm" href="/login?next=/library">
                        {t("libraryPage.login")}
                      </Link>
                    ) : k === "audio" ? (
                      <button type="button" className="btn ghost sm" onClick={() => setPlaying(playing === i.id ? null : i.id)}>
                        <Icon name={playing === i.id ? "x" : "play"} size="s" />
                        {playing === i.id ? t("libraryPage.close") : t("libraryPage.play")}
                      </button>
                    ) : (
                      <a className="btn ghost sm" href={k === "video" ? playUrl : url} target="_blank" rel="noopener noreferrer">
                        <Icon name={k === "video" ? "play" : "download"} size="s" />
                        {k === "video" ? t("libraryPage.play") : t("libraryPage.download")}
                      </a>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </div>
    </section>
  );
}
