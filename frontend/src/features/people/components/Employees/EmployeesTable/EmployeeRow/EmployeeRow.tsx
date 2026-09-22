import { Avatar, Badge } from "@/shared/components/ui";
import {
  getDepartmentColor,
  getDepartmentName,
} from "@/shared/helpers/department.helpers";
import { EMPLOYEES_CONTENT } from "@/features/people/content";
import type { User } from "@/features/people/types";

interface EmployeeRowProps {
  user: User;
}

export default function EmployeeRow({ user }: EmployeeRowProps) {
  return (
    <tr className="border-b border-asquare-border transition-colors duration-200 last:border-0 hover:bg-asquare-muted/40">
      <td className="px-5 py-3.5">
        <div className="flex items-center gap-3">
          <Avatar name={user.name} initials={user.initials} size="md" />
          <div className="min-w-0">
            <p className="font-medium">{user.name}</p>
            <p className="truncate text-xs text-muted">{user.email}</p>
          </div>
        </div>
      </td>
      <td className="px-3 py-3.5">
        <span className="inline-flex items-center gap-2 whitespace-nowrap text-sm">
          <span
            aria-hidden
            className="h-2.5 w-2.5 rounded-full"
            style={{ background: getDepartmentColor(user.department) }}
          />
          {getDepartmentName(user.department)}
        </span>
      </td>
      <td className="px-3 py-3.5 text-muted">{user.title}</td>
      <td className="px-3 py-3.5 text-right font-semibold tabular-nums text-asquare-primary">
        {user.points}
      </td>
      <td className="px-5 py-3.5">
        {user.leave ? (
          <>
            <Badge tone="amber" dot>
              {EMPLOYEES_CONTENT.onLeaveLabel}
            </Badge>
            <p className="mt-1 text-[11px] text-muted">{user.leave}</p>
          </>
        ) : (
          <Badge tone="green" dot>
            {EMPLOYEES_CONTENT.availableLabel}
          </Badge>
        )}
      </td>
    </tr>
  );
}
