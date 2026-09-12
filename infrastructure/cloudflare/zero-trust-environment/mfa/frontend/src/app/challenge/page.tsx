import { Challenge } from "@/features/mfa/components";
import { CHALLENGE_METADATA } from "@/shared/config";

export const metadata = CHALLENGE_METADATA;

export default function ChallengePage() {
  return <Challenge />;
}
