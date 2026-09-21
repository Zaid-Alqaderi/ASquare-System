import { Metric } from "@/shared/components/ui";
import { METRIC_ICONS } from "./DashboardMetrics.config";
import { DASHBOARD_METRICS } from "./DashboardMetrics.data";

export default function DashboardMetrics() {
  return (
    <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
      {DASHBOARD_METRICS.map(({ icon, ...metric }) => (
        <Metric key={metric.label} icon={METRIC_ICONS[icon]} {...metric} />
      ))}
    </div>
  );
}
