import type { Metadata } from "next";
import "./globals.css";
import { AppProviders } from "@/shared/providers/AppProviders";
import Providers from "./providers";

export const metadata: Metadata = {
  title: "A Square | Internal",
  description: "A Square company workspace",
};

// AppProviders (the auth gate) must wrap everything so no workspace UI renders before the Host session is verified.
export default function Layout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en" suppressHydrationWarning>
      <body className="min-h-screen bg-asquare-bg text-primary">
        <AppProviders>
          <Providers>{children}</Providers>
        </AppProviders>
      </body>
    </html>
  );
}
