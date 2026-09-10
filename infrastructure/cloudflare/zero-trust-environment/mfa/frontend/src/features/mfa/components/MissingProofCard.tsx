import { PROOF_MESSAGES } from "@/features/mfa/content/proof.content";
import { AuthCard, FormError } from "@/shared/components/ui";
import { SignInLink } from "./SignInLink";

interface MissingProofCardProps {
  title: string;
}

export function MissingProofCard({ title }: MissingProofCardProps) {
  return (
    <AuthCard
      title={title}
      description="This verification session cannot be used."
      footer={
        <p>
          <SignInLink />
        </p>
      }
    >
      <FormError message={PROOF_MESSAGES.missing} />
    </AuthCard>
  );
}
