"use client";
import Link from "next/link";
import { MdLogout } from "react-icons/md";
import { Avatar } from "@/shared/components/ui";
import { BackgroundAnimationButton } from "@/shared/components/ui/Buttons";
import {
  PAGE_HREFS,
  PAGE_ICONS,
  SIDEBAR_NAV,
  isSidebarAdminPage,
  pageLabels,
  roleLabel,
} from "@/shared/config";
import { useNavigation } from "@/shared/hooks/useNavigation";
import { useSignOut } from "@/shared/hooks/useSignOut";
import ASquareTextLogo from "../ui/ASquareTextLogo";

export { pageLabels };

export function Sidebar() {
  const { handleNavLinkClick, isNavActive } = useNavigation();
  const { signOut, pending } = useSignOut();

  return (
    <aside className="fixed inset-y-0 left-0 z-30 hidden w-64 flex-col overflow-hidden border-r border-asquare-border bg-asquare-panel p-4 md:flex">
      <div className="mb-8 flex items-center gap-3 px-2 p-4">
        <ASquareTextLogo size="xs" />
      </div>
      <nav className="flex-1 space-y-5 overflow-y-auto pb-4">
        {SIDEBAR_NAV.map(([section, items]) => (
          <div key={section}>
            <p className="mb-1 px-3 text-[10px] font-semibold tracking-wider text-muted">
              {section}
            </p>
            {items.map((item) => {
              const href = PAGE_HREFS[item];
              const Icon = PAGE_ICONS[item];
              return (
                <Link
                  key={item}
                  href={href}
                  onClick={(event) => handleNavLinkClick(event, href)}
                  className={
                    "flex items-center gap-3 rounded-lg px-3 py-2 text-[13px] font-medium transition hover:bg-asquare-muted hover:text-primary " +
                    (isNavActive(href)
                      ? "bg-asquare-muted text-primary"
                      : "text-muted")
                  }
                >
                  <span className="inline-flex w-4 items-center justify-center text-base text-asquare-primary dark:text-primary">
                    <Icon />
                  </span>
                  {pageLabels[item]}
                  {isSidebarAdminPage(item) && (
                    <span className="ml-auto rounded bg-asquare-muted px-1.5 py-0.5 text-[9px] text-asquare-accent">
                      ADMIN
                    </span>
                  )}
                </Link>
              );
            })}
          </div>
        ))}
      </nav>
      <div className="absolute bottom-5 left-4 right-4 mt-auto shrink-0 border-t border-asquare-border bg-asquare-panel pt-4 md:static">
        <div className="flex items-center gap-2">
          <Avatar name="Salsaabiel Derbas" initials="SD" />
          <div className="min-w-0">
            <p className="truncate text-xs font-semibold">Salsaabiel Derbas</p>
            <p className="truncate text-[10px] text-muted">
              {roleLabel.ADMIN} ┬╖ Marketing
            </p>
          </div>
        </div>
        <BackgroundAnimationButton
          type="button"
          onClick={() => void signOut()}
          disabled={pending}
          fillOrigin="left"
          className="mt-3 w-full cursor-pointer rounded-lg px-3 py-2.5 text-[13px] font-semibold text-on-primary transition-colors duration-200 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring disabled:pointer-events-none disabled:opacity-60 disabled:hover:translate-y-0"
          surfaceClassName="bg-asquare-primary"
          fillClassName="bg-asquare-primary-800"
          contentClassName="gap-2"
        >
          <MdLogout className="size-4" aria-hidden />
          {pending ? "Signing outΓÇª" : "Sign out"}
        </BackgroundAnimationButton>
      </div>
    </aside>
  );
}
