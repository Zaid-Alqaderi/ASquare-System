export type DashboardMetricIcon =
  "projects" | "pending" | "completed" | "overdue";

export interface DashboardMetric {
  label: string;
  value: string;
  delta: string;
  icon: DashboardMetricIcon;
}
