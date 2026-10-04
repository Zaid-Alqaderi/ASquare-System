import type { ReactNode } from "react";
import { ChatLayout } from "@/shared/layouts";
import { ProfileMenu } from "@/features/profile";

export default function Layout({ children }: { children: ReactNode }) {
  return (
    <ChatLayout
      accountMenu={<ProfileMenu key="account-menu" />}
    >
      {children}
    </ChatLayout>
  );
}
