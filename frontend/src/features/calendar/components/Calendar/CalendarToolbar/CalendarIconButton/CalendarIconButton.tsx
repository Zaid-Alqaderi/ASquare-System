import type { ReactNode } from "react";

interface CalendarIconButtonProps {
  children: ReactNode;
  label: string;
}

export default function CalendarIconButton({
  children,
  label,
}: CalendarIconButtonProps) {
  return (
    <button
      type="button"
      aria-label={label}
      className="grid h-10 w-10 place-items-center rounded-lg border border-asquare-border text-lg text-primary transition-colors duration-200 hover:border-asquare-border-strong hover:bg-asquare-muted hover:text-asquare-primary"
    >
      {children}
    </button>
  );
}
