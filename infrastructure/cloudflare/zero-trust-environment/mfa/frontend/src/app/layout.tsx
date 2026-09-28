import type { Metadata } from "next";
import { SessionGate } from "@/features/mfa/components/SessionGate";
import { SITE_METADATA } from "@/shared/config";
import { fontVariables } from "@/shared/fonts";
import { AuthLayout } from "@/shared/layouts/AuthLayout";
import "./globals.css";
import { JetBrains_Mono } from "next/font/google";
import { cn } from "@/lib/utils";

const jetbrainsMono = JetBrains_Mono({subsets:['latin'],variable:'--font-mono'});

export const metadata: Metadata = SITE_METADATA;

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="en" className={cn("font-mono", jetbrainsMono.variable)}>
      <body className={`${fontVariables} min-h-full font-body`}>
        <AuthLayout>
          <SessionGate>{children}</SessionGate>
        </AuthLayout>
      </body>
    </html>
  );
}
