"use client";

import { useState, type ReactNode } from "react";
import { Footer } from "@/shared/components/Footer";
import { Sidebar, pageLabels } from "@/shared/components/Sidebar";
import { Topbar } from "@/shared/components/Topbar";
import type { SearchItem } from "@/shared/types";

interface WorkspaceLayoutProps {
  children: ReactNode;
  searchCatalog: SearchItem[];
}

export function WorkspaceLayout({
  children,
  searchCatalog,
}: WorkspaceLayoutProps) {
  const [sidebarOpen, setSidebarOpen] = useState(false);

  return (
    <div className="workspace-root min-h-screen bg-asquare-bg text-primary">
      <Sidebar />
      <main className="flex min-h-screen flex-col md:ml-64">
        <Topbar
          onClick={() => setSidebarOpen(!sidebarOpen)}
          searchCatalog={searchCatalog}
        />
        <div className="mx-auto w-full max-w-[1550px] flex-1 p-4 md:p-8">
          {children}
        </div>
        <Footer />
      </main>
    </div>
  );
}
