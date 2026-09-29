import { CommitteeDetailPage } from "@/features/employment-portal";

export default async function EmploymentPortalCommittee({
  params,
}: {
  params: Promise<{ committeeId: string }>;
}) {
  const { committeeId } = await params;
  return <CommitteeDetailPage committeeId={committeeId} />;
}
