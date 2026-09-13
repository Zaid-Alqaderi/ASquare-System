import type { Metadata } from 'next';
import Link from 'next/link';
import "./globals.css"

export const metadata: Metadata = { title:'A Square | Internal', description:'A Square company workspace' };
export default function Layout({children}:{children:React.ReactNode}) {
  return (
    <html lang="en">
      <body data-theme="light">
        <div className="min-h-screen">
          {children}
          <footer className="border-t border-slate-200 bg-white/90 text-slate-600 backdrop-blur-sm transition-colors duration-200 dark:border-slate-800 dark:bg-slate-950/90 dark:text-slate-300">
            <div className="relative mx-auto flex max-w-7xl flex-col gap-4 px-5 py-6 text-sm md:flex-row md:items-center md:justify-between lg:px-8">
              <Link href="/" aria-label="Go to dashboard" className="flex items-center gap-3">
                <img src="/logo.svg" alt="A Square logo" className="h-8 w-8 rounded-lg object-cover" />
                <div>
                  <p className="text-sm font-semibold tracking-[0.22em] text-slate-800 dark:text-slate-100">A SQUARE</p>
                </div>
              </Link>
              <div className="text-center text-xs text-slate-500 dark:text-slate-400 md:absolute md:left-1/2 md:-translate-x-1/2">
                © 2026 A SQUARE — Internal System
              </div>
            </div>
          </footer>
        </div>
      </body>
    </html>
  );
}
