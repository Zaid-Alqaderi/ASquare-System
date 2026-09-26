import { departments } from "@/shared/config/departments.config";
import { DASHBOARD_CONTENT } from "@/features/dashboard/content";
import { DEPARTMENT_OVERVIEW } from "@/features/dashboard/data";
import { DashboardDepartmentCard } from "./DashboardDepartmentCard";

export default function DashboardDepartments() {
  const { title } = DASHBOARD_CONTENT.departments;

  return (
    <section>
      <div className="mb-3 flex items-center justify-between">
        <h2 className="font-semibold">{title}</h2>
      </div>
      <div className="grid gap-4 lg:grid-cols-3">
        {DEPARTMENT_OVERVIEW.map((overview) => {
          const department = departments.find(
            (item) => item.id === overview.department,
          );

          return department ? (
            <DashboardDepartmentCard
              key={department.id}
              department={department}
              overview={overview}
            />
          ) : null;
        })}
      </div>
    </section>
  );
}
