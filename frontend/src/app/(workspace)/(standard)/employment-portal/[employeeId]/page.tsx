import { EmployeeDetailPage } from "@/features/employment-portal";

export default async function EmploymentPortalEmployee({
  params,
}: {
  params: Promise<{ employeeId: string }>;
}) {
  const { employeeId } = await params;
  return <EmployeeDetailPage employeeId={employeeId} />;
}
