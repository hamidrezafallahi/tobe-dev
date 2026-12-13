"use client";
import Link from "next/link";
import { useEffect, useState, type FormEvent } from "react";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Field, LoadingCards, PageHead, Pill, SearchBox, Switch } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi, useAction } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";
import { profileForm, profileLimits, profilePayload, type ProfileForm, type ProgramProfile } from "@lib/programPublic";

export default function ProgramPagesDashboard() {
  const { t } = useI18n();
  const staff = hasStaffAccess(useAppSelector(s=>s.auth.role));
  const profiles = useApi<ProgramProfile[]>(staff ? "PublicPrograms/admin" : null, { id:"program-public-admin", fresh:true });
  const { run, busy } = useAction();
  const [selected, setSelected] = useState<ProgramProfile | null>(null);
  const [form,setForm] = useState<ProfileForm | null>(null);
  const [wanted,setWanted] = useState<number | null>(null);
  const [q,setQ] = useState("");
  const [initial,setInitial] = useState("");
  const dirty = Boolean(form && JSON.stringify(form)!==initial);
  const current = profiles.data?.find(p=>p.programId===selected?.programId);
  const payload = form && current ? profilePayload(form,current.programIsActive) : null;
  const choose = (p: ProgramProfile) => {
    const f=profileForm(p);
    setSelected(p); setForm(f); setInitial(JSON.stringify(f));
  };
  useEffect(()=>{const id=Number(new URLSearchParams(window.location.search).get("program"));if(Number.isInteger(id)&&id>0)setWanted(id);},[]);
  useEffect(()=>{if(wanted===null||!profiles.data)return;const p=profiles.data.find(x=>x.programId===wanted);if(p)choose(p);setWanted(null);},[wanted,profiles.data]);
  useEffect(()=>{if(!dirty)return;const before=(e:BeforeUnloadEvent)=>{e.preventDefault();e.returnValue="";};window.addEventListener("beforeunload",before);return()=>window.removeEventListener("beforeunload",before);},[dirty]);
  function select(p:ProgramProfile){if(busy||p.programId===selected?.programId)return;if(dirty&&!window.confirm(t("programPublic.unsaved")))return;choose(p);}
  function set<K extends keyof ProfileForm>(key:K,value:ProfileForm[K]){setForm(f=>f?{...f,[key]:value}:f);}
  async function save(e:FormEvent){e.preventDefault();if(!selected||!payload||busy||profiles.error||profiles.isFetching)return;const r=await run<ProgramProfile>(`PublicPrograms/${selected.programId}/profile`,"PUT",payload,t("programPublic.saved"));if(r.ok&&r.data?.programId===selected.programId){choose(r.data);void profiles.refetch();}}
  const list=(profiles.data??[]).filter(p=>p.programName.toLowerCase().includes(q.trim().toLowerCase()));
  return <DashShell title={t("programPublic.admin")}>
    <PageHead title={t("programPublic.admin")} sub={t("programPublic.adminLead")} actions={<><Link className="btn sec" href="/programs" target="_blank" rel="noopener noreferrer">{t("programPublic.title")}</Link><Link className="btn ghost" href="/dashboard/course-pages">{t("programPublic.legacy")}</Link></>}/>
    {!staff ? <Empty icon="lock" title={t("cpages.staffOnly")}/> : profiles.isLoading ? <LoadingCards n={2}/> : profiles.error ? <ErrorNote text={profiles.error} onRetry={()=>void profiles.refetch()}/> : !profiles.data?.length ? <Empty icon="book" title={t("programPublic.noProfile")} action={<Link className="btn sec" href="/dashboard/programs">{t("programs.newProgram")}</Link>}/> :
    <div className="grid grid-cols-1 gap-4 desktop:grid-cols-[minmax(220px,300px)_minmax(0,1fr)] items-start">
      <aside className="card flex flex-col gap-2 min-w-0">
        <SearchBox value={q} onChange={setQ} placeholder={t("programPublic.search")}/>
        {list.map(p=><button type="button" key={p.programId} disabled={busy} data-testid={`edit-program-${p.programId}`} aria-current={p.programId===selected?.programId?"true":undefined} className="btn sec justify-between! min-w-0 flex-wrap" onClick={()=>select(p)}><span className="break-words">{p.programName}</span><Pill tone={p.isPublished&&p.programIsActive?"ok":"out"}>{t(p.isPublished&&p.programIsActive?"programPublic.published":"programPublic.draft")}</Pill></button>)}
      </aside>
      {!form||!selected ? <div className="card"><Empty icon="book" title={t("programPublic.choose")}/></div> :
      <form className="card flex flex-col gap-4 min-w-0" onSubmit={save} data-testid="program-profile-form">
        <h2 className="h2 break-words">{selected.programName}</h2>
        {!current?.programIsActive?<p className="note warn">{t("programPublic.inactive")}</p>:null}
        <Field label={t("programPublic.language")}><input className="inp" data-testid="program-language" value={form.language} maxLength={profileLimits.language} onChange={e=>set("language",e.target.value)} disabled={busy}/></Field>
        <Field label={t("programPublic.shortDescription")} optional><textarea className="inp" data-testid="program-summary" rows={3} value={form.shortDescription} maxLength={profileLimits.shortDescription} onChange={e=>set("shortDescription",e.target.value)} disabled={busy}/></Field>
        <Field label={t("programPublic.description")} optional><textarea className="inp" data-testid="program-description" rows={7} value={form.description} maxLength={profileLimits.description} onChange={e=>set("description",e.target.value)} disabled={busy}/></Field>
        <Field label={t("programPublic.highlights")} hint={t("programPublic.highlightsHint")} optional><textarea className="inp" rows={4} value={form.highlights} maxLength={profileLimits.highlights} onChange={e=>set("highlights",e.target.value)} disabled={busy}/></Field>
        <Field label={t("programPublic.audience")} optional><textarea className="inp" rows={3} value={form.audience} maxLength={profileLimits.audience} onChange={e=>set("audience",e.target.value)} disabled={busy}/></Field>
        <Field label={t("programPublic.image")} hint={t("programPublic.imageHint")} optional><input className="inp ltr" data-testid="program-image" value={form.imageUrl} maxLength={profileLimits.imageUrl} onChange={e=>set("imageUrl",e.target.value)} disabled={busy}/></Field>
        <Field label={t("programPublic.sort")}><input className="inp ltr" inputMode="numeric" value={form.sortOrder} onChange={e=>set("sortOrder",e.target.value)} disabled={busy}/></Field>
        <label className="flex flex-wrap justify-between items-center gap-2"><span>{t("programPublic.publish")}</span><input type="checkbox" data-testid="program-publish" checked={form.isPublished} onChange={e=>set("isPublished",e.target.checked)} disabled={busy}/></label>
        <p className="sm mut">{t("programPublic.publishHint")}</p>
        {!payload?<p className="note warn sm">{t("programPublic.invalid")}</p>:null}
        <div className="flex flex-wrap gap-2"><button type="submit" className="btn pri" data-testid="program-save" disabled={busy||profiles.isFetching||!payload||!dirty}>{t("common.save")}</button>{selected.isPublished&&selected.programIsActive?<Link className="btn sec" href={`/programs/${selected.programId}`} target="_blank" rel="noopener noreferrer">{t("programPublic.view")}</Link>:null}</div>
      </form>}
    </div>}
  </DashShell>;
}
