import { EmployeeDetailPage, EmploymentPortalAccessGate } from "@/features/employment-portal";

export default async function EmploymentPortalEmployee({
  params,
}: {
  params: Promise<{ employeeId: string }>;
}) {
  const { employeeId } = await params;
  return (
    <EmploymentPortalAccessGate>
      <EmployeeDetailPage employeeId={employeeId} />
    </EmploymentPortalAccessGate>
  );
}
