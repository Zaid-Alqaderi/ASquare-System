import type { Metadata } from "next";
import "./globals.css";
import Providers from "./providers";

export const metadata: Metadata = {
  title: "A Square | Internal",
  description: "A Square company workspace",
};

export default function Layout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en" suppressHydrationWarning>
      <body className="min-h-screen bg-asquare-bg text-primary">
        <Providers>{children}</Providers>
      </body>
    </html>
  );
}
