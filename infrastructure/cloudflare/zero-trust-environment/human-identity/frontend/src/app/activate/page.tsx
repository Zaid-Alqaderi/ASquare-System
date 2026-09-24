import { cookies } from "next/headers";
import {
  ActivateAccount,
  ActivateAccountUnavailable,
} from "@/features/auth/components";
import { ACTIVATION_PROOF_COOKIE_NAME } from "@/features/auth/config";
import { ACTIVATE_METADATA } from "@/shared/config";

export const metadata = ACTIVATE_METADATA;

function readToken(value: string | string[] | undefined): string {
  if (typeof value === "string") {
    return value.trim();
  }

  if (Array.isArray(value) && typeof value[0] === "string") {
    return value[0].trim();
  }

  return "";
}

interface ActivatePageProps {
  searchParams: Promise<{ token?: string | string[] }>;
}
export default async function ActivatePage({
  searchParams,
}: ActivatePageProps) {
  const params = await searchParams;
  const token = readToken(params.token);

  if (token) {
    return <ActivateAccount key="activation-token" token={token} />;
  }

  const cookieStore = await cookies();
  const proof = cookieStore.get(ACTIVATION_PROOF_COOKIE_NAME);

  if (!proof?.value) {
    return <ActivateAccountUnavailable />;
  }

  return <ActivateAccount key="activation-form" />;
}
