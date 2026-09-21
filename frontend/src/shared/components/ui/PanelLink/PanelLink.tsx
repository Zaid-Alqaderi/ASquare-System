import Link from "next/link";
import type { ReactNode } from "react";
import { FiArrowRight } from "react-icons/fi";

interface PanelLinkProps {
  href: string;
  children: ReactNode;
}

/** Compact "view all" style link used in panel and section headers. */
export default function PanelLink({ href, children }: PanelLinkProps) {
  return (
    <Link
      href={href}
      className="group inline-flex items-center gap-1 rounded-md px-1 py-1 text-xs font-semibold text-asquare-primary transition-colors duration-200 hover:text-asquare-accent"
    >
      {children}
      <FiArrowRight
        aria-hidden
        className="transition-transform duration-200 group-hover:translate-x-0.5"
      />
    </Link>
  );
}
