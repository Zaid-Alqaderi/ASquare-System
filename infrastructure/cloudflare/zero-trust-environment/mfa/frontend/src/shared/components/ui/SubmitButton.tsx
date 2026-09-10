import type { ButtonHTMLAttributes } from "react";
import clsx from "clsx";

interface SubmitButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  loading?: boolean;
  loadingLabel?: string;
}

export function SubmitButton({
  children,
  loading = false,
  loadingLabel = "Working…",
  disabled,
  className,
  ...buttonProps
}: SubmitButtonProps) {
  const isDisabled = disabled || loading;

  return (
    <button
      type="submit"
      className={clsx(
        "inline-flex w-full min-h-11 cursor-pointer items-center justify-center rounded-lg border-0 bg-asquare-primary px-4 py-3 font-semibold text-on-primary no-underline transition-colors duration-200 hover:bg-asquare-primary-600 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40 disabled:cursor-not-allowed disabled:opacity-70",
        className,
      )}
      disabled={isDisabled}
      aria-busy={loading || undefined}
      {...buttonProps}
    >
      {loading ? loadingLabel : children}
    </button>
  );
}
