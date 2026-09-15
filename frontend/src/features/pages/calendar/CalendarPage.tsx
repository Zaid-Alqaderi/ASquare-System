import { FeaturePage } from '@/features/dashboard/components/FeaturePage';
import type { PageFeatureProps } from '../types';

export function CalendarPage({ createRequest = 0 }: PageFeatureProps) {
  return <FeaturePage page="calendar" createRequest={createRequest} />;
}