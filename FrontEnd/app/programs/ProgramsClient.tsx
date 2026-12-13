"use client";
import Link from "next/link";
import { useState } from "react";
import { useI18n } from "@lib/i18n/useI18n";
import { filterPrograms, safeProgramImage, type ProgramCard } from "@lib/programPublic";
import { Empty, Field, Lvl, SearchBox } from "@components/ui/kit";

export default function ProgramsClient({items,initialLanguage,initialLevel}:{items:ProgramCard[];initialLanguage:string;initialLevel:string}) {
  const {t}=useI18n();
  const languages=[...new Set(items.map(p=>p.language))];
  const levels=[...new Set(items.flatMap(p=>p.levels))];
  const [language,setLanguage]=useState(languages.includes(initialLanguage)?initialLanguage:"");
  const [level,setLevel]=useState(levels.includes(initialLevel)?initialLevel:"");
  const [q,setQ]=useState("");
  const [open,setOpen]=useState(false);
  const list=filterPrograms(items,language,level,q,open);
  return <section className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 py-8 flex flex-col gap-5">
    <div className="card grid grid-cols-1 sm:grid-cols-2 desktop:grid-cols-4 gap-3 items-end">
      <Field label={t("programPublic.search")}><SearchBox value={q} onChange={setQ} placeholder={t("programPublic.search")}/></Field>
      <Field label={t("programPublic.language")}><select className="inp" value={language} data-testid="program-language-filter" onChange={e=>setLanguage(e.target.value)}><option value="">{t("programPublic.all")}</option>{languages.map(l=><option key={l}>{l}</option>)}</select></Field>
      <Field label={t("programPublic.level")}><select className="inp" value={level} data-testid="program-level-filter" onChange={e=>setLevel(e.target.value)}><option value="">{t("programPublic.all")}</option>{levels.map(l=><option key={l}>{l}</option>)}</select></Field>
      <label className="flex items-center gap-2 sm"><input type="checkbox" checked={open} onChange={e=>setOpen(e.target.checked)}/>{t("programPublic.openOnly")}</label>
    </div>
    {!list.length?<Empty icon="book" title={t("programPublic.empty")}/>:<div className="grid grid-cols-1 sm:grid-cols-2 desktop:grid-cols-3 gap-4">
      {list.map(p=><article key={p.id} data-testid={`public-program-${p.id}`} className="card flex flex-col gap-3 min-w-0">
        {safeProgramImage(p.imageUrl)?<img src={safeProgramImage(p.imageUrl)!} alt="" className="w-full aspect-[16/9] object-cover rounded-lg" loading="lazy" referrerPolicy="no-referrer"/>:null}
        <span className="xs mut">{p.language}</span><h2 className="h2 break-words"><Link href={`/programs/${p.id}`}>{p.name}</Link></h2>
        {p.shortDescription?<p className="sm break-words">{p.shortDescription}</p>:null}
        <div className="flex gap-1 flex-wrap">{p.levels.map(l=><Lvl key={l} level={l}/>)}</div>
        <p className="sm mut">{t("programPublic.openCount",{count:p.openClassCount})}</p>
        <Link className="btn sec mt-auto" href={`/programs/${p.id}`}>{t("programPublic.view")}</Link>
      </article>)}
    </div>}
  </section>;
}
