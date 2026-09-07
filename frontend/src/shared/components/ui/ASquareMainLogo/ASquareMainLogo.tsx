import clsx from "clsx";
import { useId, type SVGProps } from "react";

const LOGO_PATHS = {
  left: "M171.698 47.8313L200.903 0.5H0.499939V381.5L52.1951 275.424V57.2304L48.8383 54.2093L54.2092 47.8313H171.698Z",
  right:
    "M280.46 49.5097L252.934 0.5H432.188V381.5L380.493 275.424V57.2304L383.85 54.2093L378.479 47.8313L280.46 49.5097Z",
  base: "M373.108 381.5L348.267 333.498H85.0921L62.937 381.5H373.108Z",
} as const;

const LOGO_VIEW_BOX = {
  left: "0.5 0.5 200.403 381",
  right: "252.934 0.5 179.254 381",
  base: "62.937 333.498 310.171 48.002",
  full: "0 0 433 382",
} as const;

type LogoShape = keyof typeof LOGO_VIEW_BOX;
type LogoPiece = keyof typeof LOGO_PATHS;

interface LogoGradient {
  from: string;
  to: string;
  via?: string;
}

interface ASquareMainLogoProps extends SVGProps<SVGSVGElement> {
  size?: number;
  shape?: LogoShape;
  colors?: Partial<Record<LogoPiece, string>>;
  gradient?: LogoGradient;
}

const ASquareMainLogo = ({
  size = 48,
  shape = "right",
  colors,
  gradient,
  fill = "currentColor",
  width,
  height,
  className,
  "aria-label": ariaLabel,
  "aria-hidden": ariaHidden,
  role,
  ...props
}: ASquareMainLogoProps) => {
  const reactId = useId();
  const gradientId = `logo-gradient-${reactId.replaceAll(":", "")}`;
  const resolvedFill = gradient ? `url(#${gradientId})` : fill;
  const pieces: LogoPiece[] =
    shape === "full" ? ["left", "right", "base"] : [shape];
  const isDecorative = ariaHidden ?? !ariaLabel;

  return (
    <svg
      viewBox={LOGO_VIEW_BOX[shape]}
      width={width}
      height={height ?? size}
      fill="none"
      xmlns="http://www.w3.org/2000/svg"
      className={clsx("inline-block overflow-visible", className)}
      role={role ?? (isDecorative ? undefined : "img")}
      aria-label={ariaLabel}
      aria-hidden={isDecorative ? true : undefined}
      {...props}
    >
      {gradient ? (
        <defs>
          <linearGradient id={gradientId} x1="0%" y1="0%" x2="100%" y2="100%">
            <stop offset="0%" stopColor={gradient.from} />
            {gradient.via ? (
              <stop offset="50%" stopColor={gradient.via} />
            ) : null}
            <stop offset="100%" stopColor={gradient.to} />
          </linearGradient>
        </defs>
      ) : null}
      {pieces.map((piece) => (
        <path
          key={piece}
          d={LOGO_PATHS[piece]}
          fill={colors?.[piece] ?? resolvedFill}
        />
      ))}
    </svg>
  );
};

export default ASquareMainLogo;
