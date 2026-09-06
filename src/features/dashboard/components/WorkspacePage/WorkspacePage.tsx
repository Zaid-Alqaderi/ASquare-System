import { Dashboard } from "@/shared/components/Dashboard";
import type { SidebarPage } from "@/shared/config";
import { WorkspaceLayout } from "@/shared/layouts";
import { FeaturePage } from "../FeaturePage";

export function WorkspacePage({ page }: { page: SidebarPage }) {
  return (
    <WorkspaceLayout>
      {page === "dashboard" ? <Dashboard /> : <FeaturePage page={page} />}
    </WorkspaceLayout>
  );
}
