import ASquareTextLogo from "../ui/ASquareTextLogo";

export function Footer() {
  return (
    <footer className="border-t border-asquare-border bg-asquare-surface text-muted backdrop-blur-sm transition-colors duration-200">
      <div className="mx-auto flex max-w-7xl flex-col gap-4 px-5 py-6 text-sm md:flex-row md:items-center md:justify-between lg:px-8">
        <ASquareTextLogo size="xs" />
        <div className="text-xs text-muted">
          © 2026 A SQUARE — Internal workspace
        </div>
      </div>
    </footer>
  );
}
