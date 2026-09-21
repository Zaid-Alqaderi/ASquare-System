import type { DashboardMetric } from "./DashboardMetrics.types";

export const DASHBOARD_METRICS: DashboardMetric[] = [
  { label: "Active projects", value: "24", delta: "+3 this month", icon: "projects" },
  { label: "Pending tasks", value: "42", delta: "8 due today", icon: "pending" },
  { label: "Completed tasks", value: "186", delta: "+12% vs Aug", icon: "completed" },
  { label: "Budget remaining", value: "$68,400", delta: "61% available", icon: "budget" },
];
