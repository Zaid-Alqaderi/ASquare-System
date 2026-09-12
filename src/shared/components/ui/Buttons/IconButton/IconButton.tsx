import clsx from "clsx";
import type { ButtonHTMLAttributes, Ref } from "react";
import { ICON_BUTTON_CLASS } from "./IconButton.config";

interface IconButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  children: React.ReactNode;
  ref?: Ref<HTMLButtonElement>;
}

/** Square icon control with the shared elevated glass surface. */
export default function IconButton({
  children,
  className,
  type = "button",
  ref,
  ...props
}: IconButtonProps) {
  return (
    <button
      ref={ref}
      type={type}
      className={clsx(ICON_BUTTON_CLASS, className)}
      {...props}
    >
      {children}
    </button>
  );
}
