import Link from "next/link";

export function Footer() {
  return (
    <footer className="border-t border-asquare-border bg-asquare-surface text-muted backdrop-blur-sm transition-colors duration-200">
      <div className="relative mx-auto flex max-w-7xl flex-col gap-4 px-5 py-6 text-sm md:flex-row md:items-center md:justify-between lg:px-8">
        <Link href="/" aria-label="Go to dashboard" className="flex items-center gap-3">
          <div className="grid h-8 w-8 place-items-center rounded-lg bg-asquare-secondary text-sm font-bold text-on-secondary">
            A
          </div>
          <div>
            <p className="text-sm font-semibold tracking-[0.22em] text-primary">
              A SQUARE
            </p>
          </div>
        </Link>
        <div className="text-center text-xs text-muted md:absolute md:left-1/2 md:-translate-x-1/2">
          © 2026 A SQUARE — Internal System
        </div>
      </div>
    </footer>
  );
}
