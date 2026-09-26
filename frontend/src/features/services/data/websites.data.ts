import type { Website } from "../types";

export const WEBSITES: Website[] = [
  {
    id: "main-website",
    name: "Main Website",
    domain: "asquare.co",
    status: "Live",
    environment: "Production",
    owner: "Marketing",
    lastDeploy: "Jul 12, 2026",
  },
  {
    id: "client-portal",
    name: "Client Portal",
    domain: "portal.asquare.co",
    status: "In development",
    environment: "Staging",
    owner: "IT",
    lastDeploy: "Jul 09, 2026",
  },
  {
    id: "internal-system",
    name: "Internal System",
    domain: "internal.asquare.co",
    status: "In development",
    environment: "Staging",
    owner: "IT",
    lastDeploy: "Jul 14, 2026",
  },
];
