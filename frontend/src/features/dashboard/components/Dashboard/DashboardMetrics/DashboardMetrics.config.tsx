import {
  FiCheckCircle,
  FiClock,
  FiDollarSign,
  FiLayers,
} from "react-icons/fi";
import type { ReactNode } from "react";
import type { DashboardMetricIcon } from "./DashboardMetrics.types";

export const METRIC_ICONS: Record<DashboardMetricIcon, ReactNode> = {
  projects: <FiLayers />,
  pending: <FiClock />,
  completed: <FiCheckCircle />,
  budget: <FiDollarSign />,
};
