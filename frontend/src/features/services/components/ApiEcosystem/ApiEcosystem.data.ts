import type { ApiService } from "./ApiEcosystem.types";

export const API_SERVICES: ApiService[] = [
  {
    id: "internal-api",
    name: "Internal API",
    baseUrl: "/api/internal",
    version: "v1",
    status: "In development",
    consumers: ["Internal System"],
  },
  {
    id: "public-site-api",
    name: "Public Site API",
    baseUrl: "/api/public",
    version: "v1",
    status: "Live",
    consumers: ["Main Website", "Client Portal"],
  },
  {
    id: "authentication-api",
    name: "Authentication",
    baseUrl: "/api/auth",
    version: "v1",
    status: "In development",
    consumers: ["Internal System", "Client Portal"],
  },
];
