"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

const SECTIONS = [
  { href: "/employment-portal", label: "Employees" },
  { href: "/employment-portal/committees", label: "Committees" },
  { href: "/employment-portal/permissions", label: "Permissions" },
] as const;

function activeSection(pathname: string) {
  if (pathname.startsWith("/employment-portal/committees")) return SECTIONS[1].href;
  if (pathname.startsWith("/employment-portal/permissions")) return SECTIONS[2].href;
  return SECTIONS[0].href;
}

/** Section links shared by every Employment Portal page; employee detail pages count as Employees. */
export function PortalNav() {
  const active = activeSection(usePathname() ?? "");

  return (
    <nav
      aria-label="Employment Portal sections"
      className="flex gap-1 overflow-x-auto border-b border-asquare-border"
    >
      {SECTIONS.map((section) => {
        const selected = section.href === active;
        return (
          <Link
            key={section.href}
            href={section.href}
            aria-current={selected ? "page" : undefined}
            className={`-mb-px shrink-0 border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors duration-200 ${
              selected
                ? "border-asquare-primary text-asquare-primary"
                : "border-transparent text-muted hover:text-primary"
            }`}
          >
            {section.label}
          </Link>
        );
      })}
    </nav>
  );
}
