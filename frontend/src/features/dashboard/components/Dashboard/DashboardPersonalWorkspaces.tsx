"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { MdArticle, MdNoteAlt } from "react-icons/md";
import { api } from "@/shared/lib/api";

export function DashboardPersonalWorkspaces(){
  const [pending,setPending]=useState<number|null>(null);
  useEffect(()=>{const controller=new AbortController();(async()=>{try{const caps=await api.reports.capabilities(controller.signal);if(caps.canReview){const inbox=await api.reports.list({view:"inbox",status:"Submitted",pageSize:1},controller.signal);setPending(inbox.totalCount);}else setPending(0);}catch{setPending(null);}})();return()=>controller.abort();},[]);
  const cards=[{href:"/work/reports",title:"Reports",description:pending&&pending>0?`${pending} report${pending===1?"":"s"} awaiting your review`:"Create reports and follow their review status.",Icon:MdArticle},{href:"/work/notes",title:"Private notes",description:"Keep personal notes visible only to you.",Icon:MdNoteAlt}];
  return <section><h2 className="mb-3 text-base font-semibold text-primary">Your workspaces</h2><div className="grid gap-4 sm:grid-cols-2">{cards.map(({href,title,description,Icon})=><Link key={href} href={href} className="group flex items-center gap-4 rounded-xl border border-asquare-border bg-asquare-panel p-5 shadow-card transition hover:border-asquare-primary"><span className="rounded-xl bg-asquare-muted p-3 text-asquare-primary"><Icon size={24}/></span><span><span className="block font-semibold text-primary group-hover:text-asquare-primary">{title}</span><span className="mt-1 block text-sm text-muted">{description}</span></span></Link>)}</div></section>;
}
