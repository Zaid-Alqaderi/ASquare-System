export function Footer() {
  return (
    <footer className="border-t border-asquare-border bg-asquare-surface text-muted backdrop-blur-sm transition-colors duration-200">
      <div className="mx-auto flex max-w-7xl flex-col gap-4 px-5 py-6 text-sm md:flex-row md:items-center md:justify-between lg:px-8">
        <div className="flex items-center gap-3">
          <div className="grid h-8 w-8 place-items-center rounded-lg bg-asquare-secondary text-sm font-bold text-on-secondary">
            A
          </div>
          <div>
            <p className="text-sm font-semibold tracking-[0.22em] text-primary">
              A SQUARE
            </p>
          </div>
        </div>
        <div className="text-xs text-muted">
          © 2026 A SQUARE — Internal workspace
        </div>
      </div>
    </footer>
  );
}
