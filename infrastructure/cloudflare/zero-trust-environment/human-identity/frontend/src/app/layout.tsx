import type { Metadata } from "next";
import { SITE_METADATA } from "@/shared/config";
import { fontVariables } from "@/shared/fonts";
import { AuthLayout } from "@/shared/layouts/AuthLayout";
import "./globals.css";

export const metadata: Metadata = SITE_METADATA;

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="en">
      <body className={`${fontVariables} min-h-full font-body`}>
        <AuthLayout>{children}</AuthLayout>
      </body>
    </html>
  );
}
