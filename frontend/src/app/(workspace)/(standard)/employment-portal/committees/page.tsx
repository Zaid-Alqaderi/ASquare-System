import { CommitteesPage, EmploymentPortalAccessGate } from "@/features/employment-portal";

export default function EmploymentPortalCommittees() {
  return (
    <EmploymentPortalAccessGate>
      <CommitteesPage />
    </EmploymentPortalAccessGate>
  );
}
