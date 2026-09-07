import Link from "next/link";
import clsx from "clsx";
import {
  BACKGROUND_ANIMATION_BUTTON_CLASS,
  FILL_ORIGIN_CLASS,
  type FillOrigin,
} from "./BackgroundAnimationButton.config";

interface BackgroundAnimationButtonProps {
  children: React.ReactNode;
  href?: string;
  onClick?: React.MouseEventHandler<HTMLButtonElement>;
  className?: string;
  surfaceClassName?: string;
  fillClassName?: string;
  fillOrigin?: FillOrigin;
  contentClassName?: string;
  type?: "button" | "submit" | "reset";
  disabled?: boolean;
}

export default function BackgroundAnimationButton({
  children,
  href,
  onClick,
  className,
  surfaceClassName,
  fillClassName,
  fillOrigin = "top-left",
  contentClassName,
  type = "button",
  disabled,
}: BackgroundAnimationButtonProps) {
  const classes = clsx(BACKGROUND_ANIMATION_BUTTON_CLASS.root, className);

  const content = (
    <>
      {surfaceClassName ? (
        <span
          aria-hidden
          className={clsx(
            BACKGROUND_ANIMATION_BUTTON_CLASS.surface,
            surfaceClassName,
          )}
        />
      ) : null}
      {fillClassName ? (
        <span
          aria-hidden
          className={clsx(
            BACKGROUND_ANIMATION_BUTTON_CLASS.fill,
            FILL_ORIGIN_CLASS[fillOrigin],
            fillClassName,
          )}
        />
      ) : null}
      <span
        className={clsx(
          BACKGROUND_ANIMATION_BUTTON_CLASS.content,
          contentClassName,
        )}
      >
        {children}
      </span>
    </>
  );

  if (href) {
    return (
      <Link href={href} className={classes}>
        {content}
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
      {content}
    </button>
  );
}
