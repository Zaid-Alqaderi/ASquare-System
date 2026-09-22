import { FiUsers } from "react-icons/fi";
import { EMPLOYEES_CONTENT } from "@/features/people/content";
import type { User } from "@/features/people/types";
import { EmployeeRow } from "./EmployeeRow";

interface EmployeesTableProps {
  users: User[];
}

export default function EmployeesTable({ users }: EmployeesTableProps) {
  const [department, role, points, availability] = EMPLOYEES_CONTENT.columns;
  const { empty } = EMPLOYEES_CONTENT;

  return (
    <div className="overflow-x-auto">
      <table className="w-full min-w-[720px]">
        <thead className="border-y border-asquare-border bg-asquare-muted/40 text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
          <tr>
            <th scope="col" className="px-5 py-3">{EMPLOYEES_CONTENT.employeeColumn}</th>
            <th scope="col" className="px-3 py-3">{department}</th>
            <th scope="col" className="px-3 py-3">{role}</th>
            <th scope="col" className="px-3 py-3 text-right">{points}</th>
            <th scope="col" className="px-5 py-3">{availability}</th>
          </tr>
        </thead>
        <tbody>
          {users.map((user) => (
            <EmployeeRow key={user.id} user={user} />
          ))}
        </tbody>
      </table>
      {users.length === 0 && (
        <div className="p-10 text-center">
          <span className="mx-auto grid h-12 w-12 place-items-center rounded-full bg-asquare-muted text-xl text-asquare-primary">
            <FiUsers aria-hidden />
          </span>
          <p className="mt-3 text-sm font-medium text-primary">{empty.title}</p>
          <p className="mt-1 text-xs text-muted">{empty.description}</p>
        </div>
      )}
    </div>
  );
}
