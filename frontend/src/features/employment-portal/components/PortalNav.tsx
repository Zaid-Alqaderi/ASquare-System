"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { FiLayers, FiShield, FiUsers } from "react-icons/fi";

const SECTIONS = [
  { href: "/employment-portal", label: "Employees", icon: FiUsers },
  { href: "/employment-portal/committees", label: "Committees", icon: FiLayers },
  { href: "/employment-portal/permissions", label: "Permissions", icon: FiShield },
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
      className="inline-flex w-full max-w-full gap-1 overflow-x-auto rounded-xl border border-asquare-border bg-asquare-panel p-1 shadow-card sm:w-auto"
    >
      {SECTIONS.map((section) => {
        const selected = section.href === active;
        const Icon = section.icon;
        return (
          <Link
            key={section.href}
            href={section.href}
            aria-current={selected ? "page" : undefined}
            className={`inline-flex shrink-0 items-center gap-2 rounded-lg px-3.5 py-2 text-sm font-semibold transition-colors duration-200 ${
              selected
                ? "bg-asquare-primary text-on-primary"
                : "text-muted hover:bg-asquare-muted hover:text-primary"
            }`}
          >
            <Icon className="h-4 w-4 shrink-0" aria-hidden />
            {section.label}
          </Link>
        );
      })}
    </nav>
  );
}
