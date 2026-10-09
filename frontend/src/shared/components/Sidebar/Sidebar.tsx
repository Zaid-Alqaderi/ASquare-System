"use client";
import Link from "next/link";
import { useEffect } from "react";
import { MdClose } from "react-icons/md";
import { Avatar } from "@/shared/components/ui";
import { PROFILE_HREF } from "@/features/profile/config";
import {
  PAGE_HREFS,
  PAGE_ICONS,
  SIDEBAR_NAV,
  pageLabels,
  type SidebarPage,
} from "@/shared/config";
import { useNavigation } from "@/shared/hooks/useNavigation";
import {
  employeeDisplayName,
  useCurrentEmployee,
} from "@/shared/hooks/useCurrentEmployee";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import { useVendorCapabilities } from "@/shared/hooks/useVendorCapabilities";
import {
  canAccessApiEcosystem,
  canAccessCareers,
  canAccessWebsites,
  canReviewSubmissions,
  canViewEmployment,
} from "@/shared/lib/authorization";
import type { MyPermissions } from "@/shared/lib/api";
import { useChatUnreadStore } from "@/shared/stores/chat-unread.store";
import ASquareTextLogo from "../ui/ASquareTextLogo";

export { pageLabels };

interface SidebarProps {
  open?: boolean;
  onClose?: () => void;
}

function isSidebarItemVisible(
  item: SidebarPage,
  permissions: MyPermissions | null,
  canViewVendors: boolean | undefined,
) {
  if (item === "employment") return canViewEmployment(permissions);
  if (item === "careers") return canAccessCareers(permissions);
  if (item === "services") return canReviewSubmissions(permissions);
  if (item === "websites") return canAccessWebsites(permissions);
  if (item === "api-ecosystem") return canAccessApiEcosystem(permissions);
  if (item === "vendors") return Boolean(canViewVendors);
  return true;
}

export function Sidebar({ open = false, onClose }: SidebarProps) {
  const { handleNavLinkClick, isNavActive } = useNavigation();
  const unreadMessages = useChatUnreadStore((s) => s.total);
  const employee = useCurrentEmployee();
  const name = employeeDisplayName(employee);
  const permissions = useEffectivePermissions();
  const vendorCapabilities = useVendorCapabilities();

  useEffect(() => {
    if (!open) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose?.();
    };
    document.addEventListener("keydown", onKey);
    const previousOverflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    return () => {
      document.removeEventListener("keydown", onKey);
      document.body.style.overflow = previousOverflow;
    };
  }, [open, onClose]);

  return (
    <>
      {open ? (
        <div
          aria-hidden
          className="fixed inset-0 z-40 bg-black/40 md:hidden"
          onClick={onClose}
        />
      ) : null}
      <aside
        className={
          "fixed inset-y-0 left-0 z-50 w-64 flex-col overflow-hidden border-r border-asquare-border bg-asquare-panel p-4 transition-transform duration-200 ease-out md:flex md:translate-x-0 " +
          (open ? "flex translate-x-0" : "hidden -translate-x-full md:flex")
        }
      >
        <div className="mb-8 flex items-center justify-between gap-3 px-2 p-4">
          <ASquareTextLogo size="xs" />
          <button
            type="button"
            onClick={onClose}
            aria-label="Close navigation"
            className="grid size-8 place-items-center rounded-lg text-muted transition-colors hover:bg-asquare-muted hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring md:hidden"
          >
            <MdClose className="size-5" aria-hidden />
          </button>
        </div>
        <nav className="flex-1 space-y-5 overflow-y-auto pb-4">
          {SIDEBAR_NAV.map(([section, items]) => {
            const visibleItems = items.filter((item) =>
              isSidebarItemVisible(
                item,
                permissions,
                (vendorCapabilities?.departments.length ?? 0) > 0,
              ),
            );
            if (visibleItems.length === 0) return null;

            return (
              <div key={section}>
                <p className="mb-1 px-3 text-[10px] font-semibold tracking-wider text-muted">
                  {section}
                </p>
                {visibleItems.map((item) => {
                  const href = PAGE_HREFS[item];
                  const Icon = PAGE_ICONS[item];
                  return (
                    <Link
                      key={item}
                      href={href}
                      onClick={(event) => {
                        handleNavLinkClick(event, href);
                        onClose?.();
                      }}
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
                      {item === "chat" && unreadMessages > 0 && (
                        <span
                          role="status"
                          aria-label={`${unreadMessages} unread message${unreadMessages === 1 ? "" : "s"}`}
                          data-testid="sidebar-unread-dot"
                          className="ml-auto size-2.5 rounded-full bg-asquare-destructive"
                        />
                      )}
                    </Link>
                  );
                })}
              </div>
            );
          })}
        </nav>
        <div className="absolute bottom-5 left-4 right-4 mt-auto shrink-0 border-t border-asquare-border bg-asquare-panel pt-4 md:static">
          {name && employee ? (
            <Link
              href={PROFILE_HREF}
              className="flex items-center gap-2"
              data-testid="sidebar-user"
            >
              <Avatar name={name} employeeId={employee?.employeeId} />
              <div className="min-w-0">
                <p className="truncate text-xs font-semibold">{name}</p>
                <p className="truncate text-[10px] text-muted">
                  {employee.email}
                </p>
              </div>
            </Link>
          ) : null}
        </div>
      </aside>
    </>
  );
}
