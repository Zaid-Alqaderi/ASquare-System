import type { ReactNode } from "react";
import { WorkspaceLayout } from "@/shared/layouts";
import { ProfileMenu } from "@/features/profile";
import { SEARCH_CATALOG } from "../search-catalog";

// The shell (sidebar, topbar, footer) lives here so it persists between
// navigations and only the page content swaps.
export default function Layout({ children }: { children: ReactNode }) {
  return (
    <WorkspaceLayout
      searchCatalog={SEARCH_CATALOG}
      accountMenu={<ProfileMenu key="account-menu" />}
    >
      {children}
    </WorkspaceLayout>
  );
}
