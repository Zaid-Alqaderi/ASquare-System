import {
  FiAlertTriangle,
  FiCheckCircle,
  FiClock,
  FiLayers,
} from "react-icons/fi";
import type { ReactNode } from "react";
import type { DashboardMetricIcon } from "../types";

export const METRIC_ICONS: Record<DashboardMetricIcon, ReactNode> = {
  projects: <FiLayers />,
  pending: <FiClock />,
  completed: <FiCheckCircle />,
  overdue: <FiAlertTriangle />,
};
