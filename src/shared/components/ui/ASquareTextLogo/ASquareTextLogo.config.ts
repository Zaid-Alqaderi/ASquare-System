import { ASquareTextLogoSize } from "./ASquareTextLogo.types";  

export const LOGO_SIZES: Record<
  ASquareTextLogoSize,
  { width: number; height: number; className: string }
> = {
  xs: { width: 108, height: 20, className: "h-5" },
  sm: { width: 130, height: 24, className: "h-6" },
  md: { width: 152, height: 28, className: "h-7" },
  lg: { width: 195, height: 36, className: "h-9" },
  xl: { width: 260, height: 48, className: "h-12" },
};
