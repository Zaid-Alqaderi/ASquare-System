import { EmploymentPortalAccessGate, EmploymentPortalPage } from "@/features/employment-portal";

export default function EmploymentPortal() {
  return (
    <EmploymentPortalAccessGate>
      <EmploymentPortalPage />
    </EmploymentPortalAccessGate>
  );
}
