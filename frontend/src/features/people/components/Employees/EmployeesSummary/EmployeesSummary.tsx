import { Stat } from "@/shared/components/ui";
import type { User } from "@/features/people/types";
import { EMPLOYEES_CONTENT } from "@/features/people/content";

interface EmployeesSummaryProps {
  users: User[];
}

export default function EmployeesSummary({ users }: EmployeesSummaryProps) {
  const { summary } = EMPLOYEES_CONTENT;
  const onLeave = users.filter((user) => user.leave).length;

  return (
    <div className="grid gap-4 sm:grid-cols-3">
      <Stat label={summary.total} value={String(users.length)} />
      <Stat label={summary.active} value={String(users.length - onLeave)} />
      <Stat label={summary.onLeave} value={String(onLeave)} />
    </div>
  );
}
