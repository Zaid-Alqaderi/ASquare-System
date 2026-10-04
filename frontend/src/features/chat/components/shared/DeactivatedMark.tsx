import { FiUserX } from "react-icons/fi";

/** A small mark next to a person whose account has been deactivated. Hover (or focus) shows what it means. */
export function DeactivatedMark({ className = "" }: { className?: string }) {
  return (
    <span
      role="img"
      aria-label="Deactivated account"
      title="Deactivated account"
      data-testid="deactivated-mark"
      className={`inline-flex shrink-0 cursor-help align-middle text-asquare-warning ${className}`}
    >
      <FiUserX aria-hidden className="h-3.5 w-3.5" />
    </span>
  );
}
