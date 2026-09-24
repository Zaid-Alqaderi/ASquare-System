import { cookies } from "next/headers";
import { Enroll } from "@/features/mfa/components";
import { MissingProofCard } from "@/features/mfa/components/MissingProofCard";
import { MFA_ENROLLMENT_PROOF_COOKIE_NAME } from "@/features/mfa/config";
import { ENROLL_MESSAGES } from "@/features/mfa/content/enroll.content";
import { ENROLL_METADATA } from "@/shared/config";

export const metadata = ENROLL_METADATA;

function readToken(value: string | string[] | undefined): string {
  if (typeof value === "string") {
    return value.trim();
  }

  if (Array.isArray(value) && typeof value[0] === "string") {
    return value[0].trim();
  }

  return "";
}

interface EnrollmentPageProps {
  searchParams: Promise<{ token?: string | string[] }>;
}

export default async function EnrollmentPage({
  searchParams,
}: EnrollmentPageProps) {
  const params = await searchParams;
  const token = readToken(params.token);

  if (token) {
    return <Enroll key="enrollment-token" token={token} />;
  }

  const cookieStore = await cookies();
  const proof = cookieStore.get(MFA_ENROLLMENT_PROOF_COOKIE_NAME);

  if (!proof?.value) {
    return <MissingProofCard title={ENROLL_MESSAGES.setupTitle} />;
  }

  return <Enroll key="enrollment-form" />;
}
