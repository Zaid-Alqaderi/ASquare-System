const REVEAL_PANEL_SCROLL_SELECTOR = "[data-reveal-panel-scroll]";
const SCROLL_RETRY_DELAYS_MS = [0, 50, 150, 200, 250];

let pendingSection: string | null = null;
let cancelScroll: (() => void) | null = null;
let activeScrollTarget: string | null = null;

export function setPendingSection(targetId: string | null): void {
  pendingSection = targetId;
}

function clearPendingSection(): void {
  pendingSection = null;
}

export function cancelPendingScroll(): void {
  cancelScroll?.();
  cancelScroll = null;
  activeScrollTarget = null;
}

function updateUrlHash(targetId: string): void {
  const url = new URL(window.location.href);
  url.hash = targetId;
  history.replaceState(history.state, "", url.toString());
}

export function scheduleScroll(targetId: string): void {
  if (activeScrollTarget === targetId) {
    return;
  }

  cancelPendingScroll();
  activeScrollTarget = targetId;
  cancelScroll = scrollToNavTargetWhenReady(targetId);
}

function scrollToNavTargetWhenReady(
  targetId: string,
  maxAttempts = 300,
): () => void {
  let attempts = 0;
  let frameId = 0;

  const cancel = () => {
    if (frameId) {
      cancelAnimationFrame(frameId);
    }

    frameId = 0;
  };

  const finishScroll = () => {
    clearPendingSection();
    updateUrlHash(targetId);
    activeScrollTarget = null;
    cancel();
  };

  const tryScroll = () => {
    const target = document.getElementById(targetId);

    if (target) {
      navigateToNavTarget(targetId);
      finishScroll();
      return;
    }

    attempts += 1;

    if (attempts >= maxAttempts) {
      activeScrollTarget = null;
      cancel();
      return;
    }

    frameId = requestAnimationFrame(tryScroll);
  };

  frameId = requestAnimationFrame(tryScroll);

  return cancel;
}

export function resolvePendingSectionScroll(): void {
  const targetId = pendingSection ?? window.location.hash.slice(1);

  if (!targetId) return;

  scheduleScroll(targetId);
}

export function bootstrapNavigationScroll(): () => void {
  const timeoutIds = SCROLL_RETRY_DELAYS_MS.map((delay) =>
    window.setTimeout(resolvePendingSectionScroll, delay),
  );

  return () => {
    for (const id of timeoutIds) {
      window.clearTimeout(id);
    }
  };
}

export function scrollToPageTop(): void {
  cancelPendingScroll();
  clearPendingSection();

  const url = new URL(window.location.href);
  if (url.hash) {
    url.hash = "";
    history.replaceState(history.state, "", url.toString());
  }

  navigateToNavTarget();
}

function scrollRevealPanelTarget(target: HTMLElement): void {
  window.scrollTo({
    top: document.documentElement.scrollHeight,
    behavior: "smooth",
  });

  const scrollPanel = () =>
    target.scrollIntoView({ behavior: "smooth", block: "start" });

  const onScrollEnd = () => {
    window.removeEventListener("scrollend", onScrollEnd);
    scrollPanel();
  };

  window.addEventListener("scrollend", onScrollEnd, { once: true });
  window.setTimeout(() => {
    window.removeEventListener("scrollend", onScrollEnd);
    scrollPanel();
  }, 900);
}

function navigateToNavTarget(targetId?: string): void {
  if (!targetId) {
    window.scrollTo({ top: 0, behavior: "smooth" });

    const panelScroller = document.querySelector(REVEAL_PANEL_SCROLL_SELECTOR);

    if (panelScroller instanceof HTMLElement) {
      panelScroller.scrollTo({ top: 0, behavior: "smooth" });
    }

    return;
  }

  const target = document.getElementById(targetId);

  if (!target) return;

  if (target.closest(REVEAL_PANEL_SCROLL_SELECTOR)) {
    scrollRevealPanelTarget(target);
    return;
  }

  target.scrollIntoView({ behavior: "smooth", block: "start" });
}

export function registerNavigationListeners(): () => void {
  const onHashChange = () => {
    setPendingSection(window.location.hash.slice(1) || null);
    bootstrapNavigationScroll();
  };

  window.addEventListener("hashchange", onHashChange);

  if (window.location.hash) {
    setPendingSection(window.location.hash.slice(1));
    bootstrapNavigationScroll();
  }

  return () => {
    window.removeEventListener("hashchange", onHashChange);
  };
}
