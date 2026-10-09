import { CommitteeDetailPage, EmploymentPortalAccessGate } from "@/features/employment-portal";

export default async function EmploymentPortalCommittee({
  params,
}: {
  params: Promise<{ committeeId: string }>;
}) {
  const { committeeId } = await params;
  return (
    <EmploymentPortalAccessGate>
      <CommitteeDetailPage committeeId={committeeId} />
    </EmploymentPortalAccessGate>
  );
}
