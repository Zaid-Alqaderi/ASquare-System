"use client";

import { useState, type ReactNode } from "react";
import { Footer } from "@/shared/components/Footer";
import { Sidebar } from "@/shared/components/Sidebar";
import { Topbar } from "@/shared/components/Topbar";
import { AuthGate } from "@/shared/providers";

export function WorkspaceLayout({ children }: { children: ReactNode }) {
  const [sidebarOpen, setSidebarOpen] = useState(false);

  return (
    <AuthGate>
      <div className="workspace-root min-h-screen bg-asquare-bg text-primary">
        <Sidebar />
        <main className="md:ml-64">
          <Topbar onClick={() => setSidebarOpen(!sidebarOpen)} />
          <div className="mx-auto max-w-[1550px] p-4 md:p-8 flex-1">
            {children}
          </div>
          <Footer />
        </main>
      </div>
    </AuthGate>
  );
}
