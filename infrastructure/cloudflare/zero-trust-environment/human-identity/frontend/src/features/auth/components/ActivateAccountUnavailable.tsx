import Link from "next/link";
import { LOGIN_ROUTE } from "@/features/auth/config";
import { ACTIVATE_ACCOUNT_MESSAGES } from "@/features/auth/content/activate-account.content";
import { AuthCard, FormError } from "@/shared/components/ui";

export function ActivateAccountUnavailable({
  description = "This activation link cannot be used.",
  message = ACTIVATE_ACCOUNT_MESSAGES.invalid,
}: {
  description?: string;
  message?: string;
}) {
  return (
    <AuthCard
      title="Activate your account"
      description={description}
      footer={
        <p>
          <Link
            className="w-fit font-semibold text-asquare-primary no-underline transition-colors duration-200 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
            href={LOGIN_ROUTE}
          >
            Back to sign in
          </Link>
        </p>
      }
    >
      <FormError message={message} />
    </AuthCard>
  );
}
