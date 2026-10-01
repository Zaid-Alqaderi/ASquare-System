"use client";

import { useState, type ReactNode } from "react";
import { Sidebar } from "@/shared/components/Sidebar";
import { Topbar } from "@/shared/components/Topbar";
import type { SearchItem } from "@/shared/types";

interface ChatLayoutProps {
  children: ReactNode;
  searchCatalog: SearchItem[];
  /** The signed-in person's menu, supplied by the app so the shell does not depend on a feature. */
  accountMenu: ReactNode;
}

// Messages is an app-style page: sidebar and topbar, then the chat fills the
// rest of the screen edge to edge, with no page padding and no footer.
export function ChatLayout({
  children,
  searchCatalog,
  accountMenu,
}: ChatLayoutProps) {
  const [sidebarOpen, setSidebarOpen] = useState(false);
  const closeSidebar = () => setSidebarOpen(false);

  return (
    <div className="workspace-root min-h-screen bg-asquare-bg text-primary">
      <Sidebar open={sidebarOpen} onClose={closeSidebar} />
      <main className="flex h-screen flex-col md:ml-64">
        <Topbar
          onClick={() => setSidebarOpen((open) => !open)}
          searchCatalog={searchCatalog}
          accountMenu={accountMenu}
        />
        <div className="flex min-h-0 w-full flex-1 flex-col">{children}</div>
      </main>
    </div>
  );
}
