"use client";

import { usePathname } from "next/navigation";

import {
  goToPage,
  goToPageSection,
  scrollToSection,
  bindAppNavigate,
} from "@/shared/helpers/navigation/go-to-page.helpers";
import {
  handleNavLinkClick,
  isNavActive,
} from "@/shared/helpers/navigation/nav-link.helpers";
import {
  scrollToPageTop,
  registerNavigationListeners,
  resolvePendingSectionScroll,
  bootstrapNavigationScroll,
} from "@/shared/helpers/navigation/scroll-into-view.helpers";

/**
 * Page and section navigation for client components.
 *
 * - `scrollToPageTop()` — top of the current page, clears the hash
 * - `scrollToSection(id)` — smooth-scroll to `#id` on the current page
 * - `goToPage(href)` — route change; `/#about` also scrolls after load
 * - `goToPageSection(href, id)` — go to `href`, then scroll to `#id`
 * - `handleNavLinkClick(event, href)` — intercept a nav `<a>` click
 * - `isNavActive(href)` — whether `href` matches the current pathname
 */
export function useNavigation() {
  const pathname = usePathname();

  return {
    scrollToPageTop,
    scrollToSection,
    goToPage,
    goToPageSection,
    handleNavLinkClick,
    isNavActive: (href: string) => isNavActive(pathname, href),
    registerNavigationListeners,
    resolvePendingSectionScroll,
    bindAppNavigate,
    bootstrapNavigationScroll,
  };
}
