"use client";

import Link from "next/link";
import Image from "next/image";
import clsx from "clsx";
import { useThemeStore } from "@/shared/stores/theme.store";
import { useNavigation } from "@/shared/hooks/useNavigation";
import { PAGE_HREFS } from "@/shared/config";
import { LOGO_SIZES } from "./ASquareTextLogo.config";
import { ASquareTextLogoSize } from "./ASquareTextLogo.types";

const ASquareTextLogo = ({ size = "md" }: { size?: ASquareTextLogoSize }) => {
  const { handleNavLinkClick } = useNavigation();
  const theme = useThemeStore((state) => state.theme);
  const isDark = theme === "dark";
  const src = isDark
    ? "/images/asquare-logos/text-logo/text-logo-white.png"
    : "/images/asquare-logos/text-logo/text-logo-colored.png";
  const { width, height, className: sizeClassName } = LOGO_SIZES[size];

  return (
    <Link
      href={PAGE_HREFS.dashboard}
      onClick={(event) => handleNavLinkClick(event, PAGE_HREFS.dashboard)}
      className="inline-flex items-center"
    >
      <Image
        key={src}
        src={src}
        alt="A Square"
        width={width}
        height={height}
        quality={100}
        unoptimized
        priority
        className={clsx(
          "object-contain transition-all duration-100",
          sizeClassName,
          isDark ? "hover:opacity-70" : "hover:brightness-75",
        )}
        style={{ width: "auto" }}
      />
    </Link>
  );
};

export default ASquareTextLogo;
