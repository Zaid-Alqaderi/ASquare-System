import { DEPARTMENT_COLORS, type DepartmentColorKey } from "@/shared/colors/colors";

export function DepartmentDot({ id }: { id: string }) {
  const color = DEPARTMENT_COLORS[id as DepartmentColorKey]?.className;
  return (
    <span
      className={
        "mr-2 inline-block h-2 w-2 rounded-full " +
        (color || "bg-asquare-accent")
      }
    />
  );
}
