import { ASquareTextLogoSize } from "./ASquareTextLogo.types";

export const LOGO_SIZES: Record<
  ASquareTextLogoSize,
  { width: number; height: number; className: string }
> = {
  // Height-only CSS size; width stays auto via the Image style so Next does not warn.
  xs: { width: 108, height: 20, className: "h-5 w-auto" },
  sm: { width: 130, height: 24, className: "h-6 w-auto" },
  md: { width: 152, height: 28, className: "h-7 w-auto" },
  lg: { width: 195, height: 36, className: "h-9 w-auto" },
  xl: { width: 260, height: 48, className: "h-12 w-auto" },
};
