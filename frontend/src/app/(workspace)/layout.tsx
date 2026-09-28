import type { ReactNode } from "react";
import { ChatProvider } from "@/features/chat";

// The chat connection lives here so unread messages can light up the sidebar
// and the bell on every page. The visual shell is chosen by the route group:
// `(standard)` for regular pages, `(chat)` for the full-screen Messages page.
export default function Layout({ children }: { children: ReactNode }) {
  return <ChatProvider>{children}</ChatProvider>;
}
