import { HOME_MESSAGES } from "@/features/mfa/content/home.content";
import { HUMAN_IDENTITY_LOGIN_URL } from "@/features/mfa/config";
import { AuthCard } from "@/shared/components/ui";

export function ContinueFromSignIn() {
  return (
    <AuthCard
      title={HOME_MESSAGES.title}
      description={HOME_MESSAGES.description}
    >
      <a
        className="inline-flex w-full min-h-11 cursor-pointer items-center justify-center rounded-lg border-0 bg-asquare-primary px-4 py-3 font-semibold text-on-primary no-underline transition-colors duration-200 hover:bg-asquare-primary-600 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
        href={HUMAN_IDENTITY_LOGIN_URL}
      >
        {HOME_MESSAGES.action}
      </a>
    </AuthCard>
  );
}
