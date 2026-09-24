import type { ReactNode } from "react";

export function AuthLayout({ children }: { children: ReactNode }) {
  return (
    <>
      <a
        className="sr-only focus:not-sr-only focus:absolute focus:left-4 focus:top-4 focus:z-50 focus:rounded-lg focus:bg-asquare-panel focus:px-3 focus:py-2 focus:text-primary focus:ring-2 focus:ring-asquare-ring"
        href="#main-content"
      >
        Skip to main content
      </a>
      <div className="flex min-h-screen items-center justify-center p-6">
        <main id="main-content" className="w-full max-w-md">
          {children}
        </main>
      </div>
    </>
  );
}
