import type { Metadata } from 'next';
import './globals.css';
export const metadata: Metadata = { title:'A Square | Internal', description:'A Square company workspace' };
export default function Layout({children}:{children:React.ReactNode}) {
  return (
    <html lang="en">
      <body data-theme="light">
        <div className="min-h-screen">
          {children}
          <footer className="border-t border-slate-200 bg-white/90 text-slate-600 backdrop-blur-sm transition-colors duration-200 dark:border-slate-800 dark:bg-slate-950/90 dark:text-slate-300">
            <div className="mx-auto flex max-w-7xl flex-col gap-4 px-5 py-6 text-sm md:flex-row md:items-center md:justify-between lg:px-8">
              <div className="flex items-center gap-3">
                <div className="grid h-8 w-8 place-items-center rounded-lg bg-brand-700 text-sm font-bold text-white">A</div>
                <div>
                  <p className="text-sm font-semibold tracking-[0.22em] text-slate-800 dark:text-slate-100">A SQUARE</p>
                </div>
              </div>
              <div className="text-xs text-slate-500 dark:text-slate-400">
                © 2026 A SQUARE — Internal workspace
              </div>
            </div>
          </footer>
        </div>
      </body>
    </html>
  );
}
