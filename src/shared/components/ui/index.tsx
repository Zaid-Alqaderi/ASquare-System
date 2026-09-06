'use client';
import type { ReactNode } from 'react';

type BadgeTone = 'slate' | 'teal' | 'amber' | 'red' | 'violet' | 'green';

const badgeClasses: Record<BadgeTone, string> = {
  slate: 'bg-slate-100 text-slate-600',
  teal: 'bg-brand-50 text-brand-700',
  amber: 'bg-amber-50 text-amber-700',
  red: 'bg-red-50 text-red-700',
  violet: 'bg-violet-50 text-violet-700',
  green: 'bg-brand-50 text-brand-700',
};

export function Badge({ children, tone = 'slate' }: { children: ReactNode; tone?: BadgeTone }) {
  return <span className={`inline-flex rounded-full px-2.5 py-1 text-[11px] font-semibold ${badgeClasses[tone]}`}>{children}</span>;
}

export function Avatar({ name, initials }: { name: string; initials?: string }) {
  const fallbackInitials = name.split(' ').map((word) => word[0]).join('').slice(0, 2);
  return <div title={name} className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-brand-100 text-[11px] font-bold text-brand-700">{initials ?? fallbackInitials}</div>;
}

export function Panel({ title, action, children, sub }: { title: ReactNode; action?: ReactNode; children: ReactNode; sub?: string }) {
  return <section className="card overflow-hidden"><div className="flex items-center justify-between px-5 py-4"><div><h2 className="font-semibold text-slate-800">{title}</h2>{sub && <p className="mt-1 text-xs text-slate-400">{sub}</p>}</div>{action}</div>{children}</section>;
}

