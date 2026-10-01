"use client";

import { useState, type ReactNode } from "react";
import { Footer } from "@/shared/components/Footer";
import { Sidebar } from "@/shared/components/Sidebar";
import { Topbar } from "@/shared/components/Topbar";
import type { SearchItem } from "@/shared/types";

interface WorkspaceLayoutProps {
  children: ReactNode;
  searchCatalog: SearchItem[];
  /** The signed-in person's menu, supplied by the app so the shell does not depend on a feature. */
  accountMenu: ReactNode;
}

export function WorkspaceLayout({
  children,
  searchCatalog,
  accountMenu,
}: WorkspaceLayoutProps) {
  const [sidebarOpen, setSidebarOpen] = useState(false);
  const closeSidebar = () => setSidebarOpen(false);

  return (
    <div className="workspace-root min-h-screen bg-asquare-bg text-primary">
      <Sidebar open={sidebarOpen} onClose={closeSidebar} />
      <main className="flex min-h-screen flex-col md:ml-64">
        <Topbar
          onClick={() => setSidebarOpen((open) => !open)}
          searchCatalog={searchCatalog}
          accountMenu={accountMenu}
        />
        <div className="mx-auto w-full max-w-[1550px] flex-1 p-4 md:p-8 2xl:max-w-[1800px] 2xl:p-10">
          {children}
        </div>
        <Footer />
      </main>
    </div>
  );
}
