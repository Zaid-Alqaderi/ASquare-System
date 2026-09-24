import type { Metadata } from "next";
import "./globals.css";
import { AppProviders } from "@/shared/providers/AppProviders";

export const metadata: Metadata = {
  title: "A Square | Internal",
  description: "A Square company workspace",
};

export default function Layout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body data-theme="light">
        <AppProviders>{children}</AppProviders>
      </body>
    </html>
  );
}
