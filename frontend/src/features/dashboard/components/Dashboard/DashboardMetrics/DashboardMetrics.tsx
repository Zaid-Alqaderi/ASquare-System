import { Metric } from "@/shared/components/ui";
import { METRIC_ICONS } from "@/features/dashboard/config";
import { DASHBOARD_CONTENT } from "@/features/dashboard/content";
import type { DashboardMetric } from "@/features/dashboard/types";

interface DashboardMetricsProps {
  metrics: DashboardMetric[];
  loading: boolean;
}

export default function DashboardMetrics({
  metrics,
  loading,
}: DashboardMetricsProps) {
  return (
    <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4 2xl:gap-6">
      {metrics.map(({ icon, ...metric }) => (
        <Metric
          key={metric.label}
          icon={METRIC_ICONS[icon]}
          {...metric}
          {...(loading
            ? { value: "…", delta: DASHBOARD_CONTENT.status.loading }
            : {})}
        />
      ))}
    </div>
  );
}
