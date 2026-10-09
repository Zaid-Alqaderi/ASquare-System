import { EmploymentPortalAccessGate, PermissionMatrixPage } from "@/features/employment-portal";

export default function EmploymentPortalPermissions() {
  return (
    <EmploymentPortalAccessGate>
      <PermissionMatrixPage />
    </EmploymentPortalAccessGate>
  );
}
