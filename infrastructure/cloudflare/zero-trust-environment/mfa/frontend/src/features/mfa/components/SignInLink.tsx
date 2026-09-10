import { HUMAN_IDENTITY_LOGIN_URL } from "@/features/mfa/config";
import type { ReactNode } from "react";

interface SignInLinkProps {
  children?: ReactNode;
}

export function SignInLink({ children = "Back to sign in" }: SignInLinkProps) {
  return (
    <a
      className="w-fit font-semibold text-asquare-primary no-underline transition-colors duration-200 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
      href={HUMAN_IDENTITY_LOGIN_URL}
    >
      {children}
    </a>
  );
}
