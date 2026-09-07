import { goToPage } from "./go-to-page.helpers";
import type { NavClickEvent } from "@/shared/types";

/** True for modified / non-primary clicks that should keep native link behavior. */
export function isModifiedClick(event: NavClickEvent) {
  return (
    event.button !== 0 ||
    event.metaKey ||
    event.ctrlKey ||
    event.shiftKey ||
    event.altKey
  );
}

/** Intercept a nav `<a>` click: skip modified clicks, then `goToPage(href)`. */
export function handleNavLinkClick(event: NavClickEvent, href: string) {
  if (isModifiedClick(event)) return false;

  event.preventDefault();
  goToPage(href);
  return true;
}

/** Pathname of an href, ignoring origin / hash / search. */
export function getPathnameFromHref(href: string) {
  return new URL(href, "https://a-square.org").pathname;
}

/** Whether a nav href is active for the current Next.js pathname. */
export function isNavActive(pathname: string, href: string) {
  const hrefPath = getPathnameFromHref(href);
  if (hrefPath === "/") return pathname === "/";
  return pathname === hrefPath || pathname.startsWith(`${hrefPath}/`);
}
