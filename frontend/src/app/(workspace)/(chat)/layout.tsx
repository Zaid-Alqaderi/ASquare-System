import type { ReactNode } from "react";
import { ChatLayout } from "@/shared/layouts";
import { ProfileMenu } from "@/features/profile";
import { SEARCH_CATALOG } from "../search-catalog";

export default function Layout({ children }: { children: ReactNode }) {
  return (
    <ChatLayout
      searchCatalog={SEARCH_CATALOG}
      accountMenu={<ProfileMenu key="account-menu" />}
    >
      {children}
    </ChatLayout>
  );
}
