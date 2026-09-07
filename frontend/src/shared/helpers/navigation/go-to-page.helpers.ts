import {
  bootstrapNavigationScroll,
  cancelPendingScroll,
  scheduleScroll,
  scrollToPageTop,
  setPendingSection,
} from "@/shared/helpers/navigation/scroll-into-view.helpers";

type AppNavigate = (pathname: string) => void;
let appNavigate: AppNavigate | null = null;

/** App Router navigate binder — set from NavigationProvider. */
export function bindAppNavigate(navigate: AppNavigate | null): void {
  appNavigate = navigate;
}

function isCurrentPath(path: string): boolean {
  if (typeof window === "undefined") return false;
  return window.location.pathname === path;
}

/**
 * 1. `href` only                  → navigate to that page
 * 2. `href` + hash, same page     → scroll to hash section
 * 3. `href` + hash, different page → navigate then scroll to hash section
 * 4. `targetId` only              → scroll to section on the current page
 * 5. nothing                      → scroll to top of current page
 */
export function navigateToSection(targetId?: string, href?: string): void {
  if (href) {
    const url = new URL(href, window.location.origin);
    const hashSection = url.hash.slice(1);

    if (isCurrentPath(url.pathname)) {
      if (hashSection) {
        setPendingSection(hashSection);
        scheduleScroll(hashSection);
      } else if (targetId) {
        setPendingSection(targetId);
        scheduleScroll(targetId);
      } else {
        scrollToPageTop();
      }
      return;
    }

    cancelPendingScroll();
    const sectionToScroll = hashSection || targetId || null;
    setPendingSection(sectionToScroll);

    const pathWithSearch = `${url.pathname}${url.search}`;
    if (appNavigate) {
      appNavigate(pathWithSearch);
    } else {
      const destination = new URL(
        pathWithSearch + (sectionToScroll ? `#${sectionToScroll}` : ""),
        window.location.origin,
      );
      window.location.assign(destination.href);
    }

    if (sectionToScroll) {
      bootstrapNavigationScroll();
    }
    return;
  }

  if (targetId) {
    setPendingSection(targetId);
    scheduleScroll(targetId);
    return;
  }

  scrollToPageTop();
}

/** Scroll to a section on the current page. */
export function scrollToSection(targetId: string): void {
  navigateToSection(targetId);
}

/** Navigate to a route. Hash in `href` scrolls after load (same page or cross-page). */
export function goToPage(href: string): void {
  navigateToSection(undefined, href);
}

/** Navigate to a route, then scroll to a section. */
export function goToPageSection(href: string, targetId: string): void {
  navigateToSection(targetId, href);
}
