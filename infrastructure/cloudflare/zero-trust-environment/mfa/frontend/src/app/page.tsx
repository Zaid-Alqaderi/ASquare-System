import { ContinueFromSignIn } from "@/features/mfa/components";
import { HOME_METADATA } from "@/shared/config";

export const metadata = HOME_METADATA;

export default function HomePage() {
  return <ContinueFromSignIn />;
}
