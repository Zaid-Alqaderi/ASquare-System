import Link from "next/link";
import clsx from "clsx";
import { PRIMARY_BUTTON_CLASS } from "./PrimaryButton.config";

interface PrimaryButtonProps {
  children: React.ReactNode;
  href?: string;
  onClick?: React.MouseEventHandler<HTMLButtonElement>;
  className?: string;
  type?: "button" | "submit" | "reset";
  disabled?: boolean;
}

export default function PrimaryButton({
  children,
  href,
  onClick,
  className,
  type = "button",
  disabled,
}: PrimaryButtonProps) {
  const classes = clsx(PRIMARY_BUTTON_CLASS, className);

  if (href) {
    return (
      <Link href={href} className={classes}>
        {children}
      </Link>
    );
  }

  return (
    <button
      type={type}
      onClick={onClick}
      disabled={disabled}
      className={classes}
    >
      {children}
    </button>
  );
}
