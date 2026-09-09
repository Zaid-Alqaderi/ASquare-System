import Link from "next/link";
import clsx from "clsx";
import { UNDERLINE_BUTTON_CLASS } from "./UnderlineButton.config";

interface UnderlineButtonProps {
  children: React.ReactNode;
  href?: string;
  onClick?: React.MouseEventHandler<HTMLButtonElement>;
  className?: string;
  type?: "button" | "submit" | "reset";
  disabled?: boolean;
}

export default function UnderlineButton({
  children,
  href,
  onClick,
  className,
  type = "button",
  disabled,
}: UnderlineButtonProps) {
  const label = href ? (
    <Link href={href} className={UNDERLINE_BUTTON_CLASS.label}>
      {children}
    </Link>
  ) : (
    <button
      type={type}
      onClick={onClick}
      disabled={disabled}
      className={clsx(
        UNDERLINE_BUTTON_CLASS.label,
        UNDERLINE_BUTTON_CLASS.labelDisabled,
      )}
    >
      {children}
    </button>
  );

  return (
    <div className={clsx(UNDERLINE_BUTTON_CLASS.wrapper, className)}>
      {label}
      <span aria-hidden className={UNDERLINE_BUTTON_CLASS.underline} />
    </div>
  );
}
