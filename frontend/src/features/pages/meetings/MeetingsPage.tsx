import { FeaturePage } from '@/features/dashboard/components/FeaturePage';
import type { PageFeatureProps } from '../types';

export function MeetingsPage({ createRequest = 0 }: PageFeatureProps) {
  return <FeaturePage page="meetings" createRequest={createRequest} />;
}