import type { Department, Role } from "@/shared/types";

export const departments: Department[] = [
  {
    id: "marketing",
    name: "Marketing",
    description: "Brand, content, campaigns and client growth.",
    color: "#6d5bd0",
  },
  {
    id: "it",
    name: "IT",
    description: "Digital products, infrastructure and technology delivery.",
    color: "#5c18ef",
  },
  {
    id: "events",
    name: "Event Planning",
    description: "Experiences, production and trusted vendor partnerships.",
    color: "#d9773c",
  },
];

export const roleLabel: Record<Role, string> = {
  ADMIN: "Administrator",
  MANAGEMENT: "Management",
  DEPARTMENT_MANAGER: "Department manager",
  EMPLOYEE: "Employee",
  FREELANCER: "Freelancer",
};
