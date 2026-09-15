import { Department } from "@/shared/types";
import { DEPARTMENT_COLORS } from "@/shared/colors/colors";

export const departments: Department[] = [
  {
    id: "marketing",
    name: "Marketing",
    description: "Brand, content, campaigns and client growth.",
    color: DEPARTMENT_COLORS.marketing.hex,
  },
  {
    id: "it",
    name: "IT",
    description: "Digital products, infrastructure and technology delivery.",
    color: DEPARTMENT_COLORS.it.hex,
  },
  {
    id: "events",
    name: "Event Planning",
    description: "Experiences, production and trusted vendor partnerships.",
    color: DEPARTMENT_COLORS.events.hex,
  },
];
