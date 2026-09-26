export type DashboardMetricIcon =
  | "projects"
  | "pending"
  | "completed"
  | "budget";

export interface DashboardMetric {
  label: string;
  value: string;
  delta: string;
  icon: DashboardMetricIcon;
}
