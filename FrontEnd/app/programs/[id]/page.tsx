import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { JsonLd } from "@components/site/blocks";
import { siteBaseUrl, siteName } from "@lib/api";
import { programStructuredData } from "@lib/programSeo";
import PublicShell from "@components/shell/PublicShell";
import { Crumbs, Lvl } from "@components/ui/kit";
import { getI18n } from "@lib/i18n/server";
import { formatFee } from "@lib/publicSite";
import { placementClassHref, safeProgramImage, type ProgramDetail } from "@lib/programPublic";
import { serverGetRecord } from "@lib/serverApi";

async function load(id:string){return /^[1-9]\d{0,9}$/.test(id)&&Number(id)<=2147483647?serverGetRecord<ProgramDetail>(`PublicPrograms/${id}`,0):null;}
export async function generateMetadata({params}:{params:Promise<{id:string}>}):Promise<Metadata>{
  const {id}=await params;const [p,{t}]=await Promise.all([load(id),getI18n()]);
  if(!p)return {title:t("programPublic.notFound"),robots:{index:false,follow:true}};
  const description=p.shortDescription||t("programPublic.lead");
  return {title:p.name,description,alternates:{canonical:`/programs/${p.id}`},openGraph:{title:p.name,description,images:safeProgramImage(p.imageUrl)?[safeProgramImage(p.imageUrl)!]:undefined}};
}
export default async function ProgramDetailPage({params}:{params:Promise<{id:string}>}){
  const {id}=await params;const [p,{t,locale,fmtDate}]=await Promise.all([load(id),getI18n()]);if(!p)notFound();
  const weekdays=locale==="fa"?["یکشنبه","دوشنبه","سه‌شنبه","چهارشنبه","پنجشنبه","جمعه","شنبه"]:["Sun","Mon","Tue","Wed","Thu","Fri","Sat"];
  return <PublicShell active="programs"><JsonLd data={programStructuredData(p,siteBaseUrl,siteName,{home:t("crumbs.home"),programs:t("programPublic.title")})}/><section className="border-b border-(--line) bg-(--card) py-8"><div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-3">
    <Crumbs items={[[t("crumbs.home"),"/"],[t("programPublic.title"),"/programs"],[p.name]]}/><span className="sm mut">{p.language}</span><h1 className="h1 break-words">{p.name}</h1>{p.shortDescription?<p className="lead break-words">{p.shortDescription}</p>:null}
  </div></section>
  <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 py-8 flex flex-col gap-6">
    <section className="grid grid-cols-1 desktop:grid-cols-[minmax(0,2fr)_minmax(0,1fr)] gap-5 items-start">
      <div className="flex flex-col gap-4 min-w-0">{p.description?<><h2 className="h2">{t("programPublic.about")}</h2><p className="whitespace-pre-wrap break-words">{p.description}</p></>:null}
        {p.audience?<div><h2 className="h3">{t("programPublic.audience")}</h2><p className="whitespace-pre-wrap break-words">{p.audience}</p></div>:null}
        {p.highlights.length?<div><h2 className="h3">{t("programPublic.highlights")}</h2><ul className="list-disc ps-6">{p.highlights.map((h,i)=><li className="break-words" key={i}>{h}</li>)}</ul></div>:null}
      </div>{safeProgramImage(p.imageUrl)?<img src={safeProgramImage(p.imageUrl)!} alt="" className="w-full aspect-[16/9] rounded-lg object-cover" referrerPolicy="no-referrer"/>:null}
    </section>
    <section className="flex flex-col gap-4"><h2 className="h2">{t("programPublic.classes")}</h2>
      {!p.openClasses.length?<p className="card sm mut">{t("programPublic.noClasses")}</p>:<div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
        {p.openClasses.map(c=><article key={c.id} id={`class-${c.id}`} data-testid={`public-program-class-${c.id}`} className="card flex flex-col gap-3 min-w-0">
          <div className="flex gap-2 items-center flex-wrap"><Lvl level={c.level}/><h3 className="h3 break-words">{c.title}</h3></div>
          <div className="sm flex flex-wrap gap-2"><span>{t("programPublic.term")}: {c.termName}</span><span>{fmtDate(c.termStartDate)} – {fmtDate(c.termEndDate)}</span></div>
          <div className="sm flex flex-wrap gap-3">{c.sessionCount!=null?<span>{t("programPublic.sessions",{count:c.sessionCount})}</span>:null}{c.durationMinutes!=null?<span>{t("programPublic.duration",{count:c.durationMinutes})}</span>:null}<span>{t("programPublic.seats",{count:c.seatsLeft,capacity:c.capacity})}</span></div>
          {c.teacherName?<p className="sm">{t("programPublic.teacher")}: {c.teacherProfileId?<Link className="lnk" href={`/teachers/${c.teacherProfileId}`}>{c.teacherName}</Link>:c.teacherName}</p>:null}
          <p className="sm">{t("programPublic.mode")}: {c.deliveryMode==="InPerson"?t("programPublic.onsite"):c.deliveryMode==="Online"?t("programPublic.online"):c.deliveryMode}</p>
          {c.slots.length?<div className="sm"><b>{t("programPublic.schedule")}</b><ul>{c.slots.map((s,i)=><li key={i}>{weekdays[s.dayOfWeek]??s.dayOfWeek} <span dir="ltr">{s.start.slice(0,5)} – {s.end.slice(0,5)}</span></li>)}</ul></div>:null}
          {c.syllabusSummary?<details className="sm"><summary>{t("programPublic.syllabus")}</summary><p className="whitespace-pre-wrap break-words">{c.syllabusSummary}</p></details>:null}
          <div className="well flex flex-wrap justify-between gap-2 mt-auto"><span>{t("programPublic.fee")}</span><b data-testid={`program-fee-${c.id}`}>{c.feeAmount===0?t("programPublic.free"):formatFee(c.feeAmount,c.feeCurrency,locale)??t("programPublic.feeUnknown")}</b></div>
          <Link className="btn pri" data-testid={`request-class-${c.id}`} href={placementClassHref(c.id)}>{t("programPublic.requestClass")}</Link>
        </article>)}
      </div>}
      <p className="sm mut">{t("programPublic.requestNote")}</p><Link className="btn pri self-start" href="/placement-request">{t("programPublic.request")}</Link>
    </section>
  </div></PublicShell>;
}
