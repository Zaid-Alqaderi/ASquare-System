import { FiSearch } from "react-icons/fi";
import { departments } from "@/shared/config/departments.config";
import { EMPLOYEES_CONTENT } from "@/features/people/content";
import type { EmployeeDepartmentFilter } from "@/features/people/hooks";

interface EmployeesToolbarProps {
  query: string;
  onQueryChange: (query: string) => void;
  department: EmployeeDepartmentFilter;
  onDepartmentChange: (department: EmployeeDepartmentFilter) => void;
}

export default function EmployeesToolbar({
  query,
  onQueryChange,
  department,
  onDepartmentChange,
}: EmployeesToolbarProps) {
  const { toolbar } = EMPLOYEES_CONTENT;
  const options = [
    { id: "all" as const, name: toolbar.allDepartments, color: null },
    ...departments.map(({ id, name, color }) => ({ id, name, color })),
  ];

  return (
    <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
      <label className="relative block w-full lg:max-w-sm">
        <span className="sr-only">{toolbar.searchLabel}</span>
        <FiSearch
          aria-hidden
          className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-subtle"
        />
        <input
          type="search"
          value={query}
          onChange={(event) => onQueryChange(event.target.value)}
          placeholder={toolbar.searchPlaceholder}
          className="h-10 w-full rounded-lg border border-asquare-input bg-asquare-muted/40 pl-10 pr-3 text-sm text-primary placeholder:text-subtle transition-colors duration-200 hover:border-asquare-border-strong"
        />
      </label>
      <div
        role="group"
        aria-label={toolbar.departmentLabel}
        className="flex flex-wrap gap-2"
      >
        {options.map((option) => {
          const selected = department === option.id;
          return (
            <button
              type="button"
              key={option.id}
              aria-pressed={selected}
              onClick={() => onDepartmentChange(option.id)}
              className={`inline-flex min-h-9 items-center gap-2 rounded-full border px-3.5 py-1.5 text-xs font-semibold transition-colors duration-200 ${selected ? "border-asquare-primary bg-asquare-primary text-on-primary shadow-sm" : "border-asquare-border bg-asquare-muted text-primary hover:border-asquare-border-strong"}`}
            >
              {option.color && (
                <span
                  aria-hidden
                  className="h-2 w-2 rounded-full ring-1 ring-white/40"
                  style={{ background: option.color }}
                />
              )}
              {option.name}
            </button>
          );
        })}
      </div>
    </div>
  );
}
