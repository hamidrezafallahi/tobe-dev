import type { Metadata } from "next";
import Link from "next/link";
import { JsonLd } from "@components/site/blocks";
import { siteBaseUrl } from "@lib/api";
import PublicShell from "@components/shell/PublicShell";
import { Crumbs } from "@components/ui/kit";
import { getI18n } from "@lib/i18n/server";
import { serverGet } from "@lib/serverApi";
import { finalLegacyManifest } from "@lib/legacyCourseRedirects";
import type { ProgramCard } from "@lib/programPublic";
import ProgramsClient from "./ProgramsClient";

export async function generateMetadata():Promise<Metadata>{const {t}=await getI18n();return {title:t("programPublic.title"),description:t("programPublic.lead"),alternates:{canonical:"/programs"}};}
export default async function ProgramsPage({searchParams}:{searchParams:Promise<{lang?:string;level?:string}>}){
  const [items,sp,{t},final]=await Promise.all([serverGet<ProgramCard[]>("PublicPrograms",0),searchParams,getI18n(),finalLegacyManifest()]);
  return <PublicShell active="programs">
    {items!==null?<JsonLd data={{"@context":"https://schema.org","@type":"ItemList",itemListElement:items.map((p,i)=>({"@type":"ListItem",position:i+1,name:p.name,url:`${siteBaseUrl}/programs/${p.id}`}))}}/>:null}
    <section className="border-b border-(--line) bg-(--card) py-8">
      <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-3">
        <Crumbs items={[[t("crumbs.home"),"/"],[t("programPublic.title")]]}/><h1 className="h1">{t("programPublic.title")}</h1><p className="lead">{t("programPublic.lead")}</p>{!final?<Link className="btn sec self-start" href={typeof sp.level==="string" && sp.level ? `/courses?level=${encodeURIComponent(sp.level)}` : "/courses"}>{t("programPublic.legacy")}</Link>:null}
      </div>
    </section>
    {items===null?<p role="alert" className="mx-auto max-w-[1240px] px-4 py-8">{t("programPublic.unavailable")}</p>:<ProgramsClient items={items} initialLanguage={typeof sp.lang==="string"?sp.lang:""} initialLevel={typeof sp.level==="string"?sp.level:""}/>}
  </PublicShell>;
}
