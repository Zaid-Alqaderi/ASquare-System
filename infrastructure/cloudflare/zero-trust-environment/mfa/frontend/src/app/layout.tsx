import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "A Square MFA",
  description: "Cloudflare Zero Trust MFA frontend.",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="en">
      <body>{children}</body>
    </html>
  );
}
