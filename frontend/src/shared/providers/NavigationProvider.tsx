"use client";

import type { ReactNode } from "react";
import { useRouter, usePathname } from "next/navigation";
import { useEffect } from "react";
import { bindAppNavigate } from "@/shared/helpers/navigation/go-to-page.helpers";
import {
  bootstrapNavigationScroll,
  cancelPendingScroll,
  registerNavigationListeners,
  resolvePendingSectionScroll,
} from "@/shared/helpers/navigation/scroll-into-view.helpers";

export function NavigationProvider({ children }: { children: ReactNode }) {
  const router = useRouter();
  const pathname = usePathname();

  useEffect(() => {
    bindAppNavigate((href) => {
      router.push(href);
    });

    return () => bindAppNavigate(null);
  }, [router]);

  useEffect(() => registerNavigationListeners(), []);

  useEffect(() => {
    cancelPendingScroll();

    const resolveAfterPaint = () => {
      requestAnimationFrame(() => {
        requestAnimationFrame(resolvePendingSectionScroll);
      });
    };

    resolveAfterPaint();
    const cancelBootstrap = bootstrapNavigationScroll();

    return () => {
      cancelBootstrap();
    };
  }, [pathname]);
  return <>{children}</>;
}
