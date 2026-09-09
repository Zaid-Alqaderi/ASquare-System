import { Dashboard } from "@/shared/components/Dashboard";
import { WorkspaceLayout } from "@/shared/layouts";

/** Current contact-route presentation, kept separate from the page entry point. */
export function ContactHero() {
  return (
    <WorkspaceLayout>
      <Dashboard />
    </WorkspaceLayout>
  );
}
